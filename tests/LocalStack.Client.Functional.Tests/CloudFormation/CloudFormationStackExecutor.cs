
using Tag = Amazon.CloudFormation.Model.Tag;

namespace LocalStack.Client.Functional.Tests.CloudFormation;

internal sealed partial class CloudFormationStackExecutor(IAmazonCloudFormation cloudFormationClient, CloudFormationResource cloudFormationResource, ILogger logger)
{
    /// <summary>Name of the Tag for the stack to store the SHA256 of the CloudFormation template</summary>
    private const string SHA256_TAG = "LocalStackAppHost_SHA256";

    /// <summary>CloudFormation statuses for when the stack is in transition all end with IN_PROGRESS</summary>
    private const string IN_PROGRESS_SUFFIX = "IN_PROGRESS";

    /// <summary>Polling interval for checking status of CloudFormation stack when creating or updating the stack.</summary>
    private TimeSpan StackPollingDelay { get; } = TimeSpan.FromSeconds(cloudFormationResource.StackPollingInterval);

    /// <summary>
    /// Using the template and configuration from the CloudFormationResource create or update
    /// the CloudFormation Stack.
    ///
    /// If a null is returned instead of the stack that implies the stack failed to be created or updated.
    /// </summary>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/>.</param>
    /// <returns></returns>
    internal async Task<Stack?> ExecuteTemplateAsync(CancellationToken cancellationToken = default)
    {
        var existingStack = await FindStackAsync(cancellationToken).ConfigureAwait(false);
        var changeSetType = await DetermineChangeSetTypeAsync(existingStack, cancellationToken).ConfigureAwait(false);

        var templateBody = await File.ReadAllTextAsync(cloudFormationResource.TemplatePath, cancellationToken).ConfigureAwait(false);
        var computedSha256 = ComputeSha256(templateBody, cloudFormationResource.CloudFormationParameters);

        (var tags, var existingSha256) = SetupTags(existingStack, changeSetType, computedSha256);

        // Check to see if the template hasn't change. If it hasn't short circuit out.
        if (!cloudFormationResource.DisableDiffCheck && string.Equals(computedSha256, existingSha256, StringComparison.Ordinal))
        {
            LogTemplateUnchanged(logger, cloudFormationResource.Name);

            return existingStack;
        }

        var templateParameters = SetupTemplateParameters();

        var changeSetId = await CreateChangeSetAsync(changeSetType, templateParameters, templateBody, tags, cancellationToken).ConfigureAwait(false);

        if (changeSetId == null)
        {
            return existingStack;
        }

        var updatedStack = await ExecuteChangeSetAsync(changeSetId, changeSetType, cancellationToken).ConfigureAwait(false);

        return IsStackInErrorState(updatedStack) ? null : updatedStack;
    }

    /// <summary>
    /// Setup the tags collection by coping the any tags for existing stacks and then updating/adding the tag recording
    /// the SHA256 for template and parameters.
    /// </summary>
    /// <param name="existingStack"></param>
    /// <param name="changeSetType"></param>
    /// <param name="computedSha256"></param>
    /// <returns></returns>
    private static (List<Tag> tags, string? existingSha256) SetupTags(Stack? existingStack, ChangeSetType changeSetType, string computedSha256)
    {
        string? existingSha256 = null;
        var tags = new List<Tag>();

        if (changeSetType == ChangeSetType.UPDATE && existingStack != null)
        {
            tags = existingStack.Tags ?? [];
        }

        var shaTag = tags.Find(x => string.Equals(x.Key, SHA256_TAG, StringComparison.Ordinal));

        if (shaTag != null)
        {
            existingSha256 = shaTag.Value;
            shaTag.Value = computedSha256;
        }
        else
        {
            tags.Add(new Tag { Key = SHA256_TAG, Value = computedSha256 });
        }

        return (tags, existingSha256);
    }

    /// <summary>
    /// Setup the template parameters from the CloudFormationResource to how the SDK expects parameters.
    /// </summary>
    /// <returns></returns>
    private List<Parameter> SetupTemplateParameters()
    {
        var templateParameters = new List<Parameter>();

        foreach (var kvp in cloudFormationResource.CloudFormationParameters)
        {
            templateParameters.Add(new Parameter { ParameterKey = kvp.Key, ParameterValue = kvp.Value });
        }

        return templateParameters;
    }

    /// <summary>
    /// Create the CloudFormation change set.
    /// </summary>
    /// <param name="changeSetType"></param>
    /// <param name="templateParameters"></param>
    /// <param name="templateBody"></param>
    /// <param name="tags"></param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/>.</param>
    /// <returns></returns>
    /// <exception cref="AwsProvisioningException"></exception>
    private async Task<string?> CreateChangeSetAsync(ChangeSetType changeSetType, List<Parameter> templateParameters, string templateBody, List<Tag> tags,
                                                     CancellationToken cancellationToken)
    {
        CreateChangeSetResponse changeSetResponse;

        try
        {
            LogCreatingChangeSet(logger);
            var capabilities = new List<string>();

            if (cloudFormationResource.DisabledCapabilities.FirstOrDefault(x => string.Equals(x, "CAPABILITY_IAM", StringComparison.OrdinalIgnoreCase)) == null)
            {
                capabilities.Add("CAPABILITY_IAM");
            }

            if (cloudFormationResource.DisabledCapabilities.FirstOrDefault(x => string.Equals(x, "CAPABILITY_NAMED_IAM", StringComparison.OrdinalIgnoreCase)) == null)
            {
                capabilities.Add("CAPABILITY_NAMED_IAM");
            }

            if (cloudFormationResource.DisabledCapabilities.FirstOrDefault(x => string.Equals(x, "CAPABILITY_AUTO_EXPAND", StringComparison.OrdinalIgnoreCase)) == null)
            {
                capabilities.Add("CAPABILITY_AUTO_EXPAND");
            }

            var changeSetRequest = new CreateChangeSetRequest
            {
                StackName = cloudFormationResource.Name,
                Parameters = templateParameters,

                // Change set name needs to be unique. Since the changeset isn't be created directly by the user the name isn't really important.
                ChangeSetName = "LocalStack-AppHost-" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture),
                ChangeSetType = changeSetType,
                Capabilities = capabilities,
                RoleARN = cloudFormationResource.RoleArn,
                TemplateBody = templateBody,
                Tags = tags
            };

            changeSetResponse = await cloudFormationClient.CreateChangeSetAsync(changeSetRequest, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException and not TimeoutException)
        {
            throw new AwsProvisioningException($"Error creating change set: {e.Message}", e);
        }

        // The change set can take a few seconds to be reviewed and be ready to be executed.
        var isAvailable = await WaitForChangeSetBeingAvailableAsync(changeSetResponse.Id, cancellationToken).ConfigureAwait(false);

        if (isAvailable)
        {
            return changeSetResponse.Id;
        }

        return null;
    }

    /// <summary>
    /// Once the change set is created execute the change set to apply the changes to the stack.
    /// </summary>
    /// <param name="changeSetId"></param>
    /// <param name="changeSetType"></param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/>.</param>
    /// <returns></returns>
    /// <exception cref="AwsProvisioningException"></exception>
    private async Task<Stack> ExecuteChangeSetAsync(string changeSetId, ChangeSetType changeSetType, CancellationToken cancellationToken)
    {
        var executeChangeSetRequest = new ExecuteChangeSetRequest { StackName = cloudFormationResource.Name, ChangeSetName = changeSetId };

        var timeChangeSetExecuted = DateTimeOffset.UtcNow;

        try
        {
            LogExecutingChangeSet(logger);

            // Execute the change set.
            await cloudFormationClient.ExecuteChangeSetAsync(executeChangeSetRequest, cancellationToken).ConfigureAwait(false);

            if (changeSetType == ChangeSetType.CREATE)
            {
                LogStackCreation(logger, cloudFormationResource.Name);
            }
            else
            {
                LogStackUpdate(logger, cloudFormationResource.Name);
            }
        }
        catch (Exception e) when (e is not OperationCanceledException and not TimeoutException)
        {
            throw new AwsProvisioningException($"Error executing CloudFormation change set: {e.Message}", e);
        }

        return await WaitStackToCompleteAsync(timeChangeSetExecuted, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    ///  Determine the type of change set to create (CREATE or UPDATE). If the stack is in an incomplete state
    ///  wait or delete the stack till it is in a ready state.
    /// </summary>
    /// <param name="stack"></param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/>.</param>
    /// <returns></returns>
    /// <exception cref="AwsProvisioningException"></exception>
    private async Task<ChangeSetType> DetermineChangeSetTypeAsync(Stack? stack, CancellationToken cancellationToken)
    {
        ChangeSetType changeSetType;

        if (stack == null || stack.StackStatus == StackStatus.REVIEW_IN_PROGRESS || stack.StackStatus == StackStatus.DELETE_COMPLETE)
        {
            changeSetType = ChangeSetType.CREATE;
        }

        // If the status was ROLLBACK_COMPLETE that means the stack failed on initial creation
        // and the resources were cleaned up. It is safe to delete the stack so we can recreate it.
        else if (stack.StackStatus == StackStatus.ROLLBACK_COMPLETE)
        {
            await DeleteRollbackCompleteStackAsync(stack, cancellationToken).ConfigureAwait(false);
            changeSetType = ChangeSetType.CREATE;
        }

        // If the status was ROLLBACK_IN_PROGRESS that means the initial creation is failing.
        // Wait to see if it goes into ROLLBACK_COMPLETE status meaning everything got cleaned up and then delete it.
        else if (stack.StackStatus == StackStatus.ROLLBACK_IN_PROGRESS)
        {
            stack = await WaitForNoLongerInProgressAsync(stack, cancellationToken).ConfigureAwait(false);

            if (stack != null && stack.StackStatus == StackStatus.ROLLBACK_COMPLETE)
            {
                await DeleteRollbackCompleteStackAsync(stack, cancellationToken).ConfigureAwait(false);
            }

            changeSetType = ChangeSetType.CREATE;
        }

        // If the status was DELETE_IN_PROGRESS then just wait for delete to complete
        else if (stack.StackStatus == StackStatus.DELETE_IN_PROGRESS)
        {
            await WaitForNoLongerInProgressAsync(stack, cancellationToken).ConfigureAwait(false);
            changeSetType = ChangeSetType.CREATE;
        }

        // The Stack state is in a normal state and ready to be updated.
        else if (stack.StackStatus == StackStatus.CREATE_COMPLETE ||
                 stack.StackStatus == StackStatus.UPDATE_COMPLETE ||
                 stack.StackStatus == StackStatus.UPDATE_ROLLBACK_COMPLETE)
        {
            changeSetType = ChangeSetType.UPDATE;
        }

        // All other states means the Stack is in an inconsistent state.
        else
        {
            throw new AwsProvisioningException($"The stack's current state of {stack.StackStatus} is invalid for updating");
        }

        return changeSetType;
    }

    /// <summary>
    /// Check to see if the state of the stack indicates the executed change set failed.
    /// </summary>
    /// <param name="stack"></param>
    /// <returns></returns>
    private static bool IsStackInErrorState(Stack stack)
    {
        if (stack.StackStatus.ToString(CultureInfo.InvariantCulture).EndsWith("FAILED", StringComparison.OrdinalIgnoreCase) ||
            stack.StackStatus.ToString(CultureInfo.InvariantCulture).EndsWith("ROLLBACK_COMPLETE", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// If a stack is in the ROLLBACK_COMPLETE if failed during initial creation. There are no resources
    /// left in the stack and it is safe to delete. If the stack is not deleted the recreation of the stack will fail.
    /// </summary>
    /// <param name="stack"></param>
    /// <param name="cancellation">A <see cref="CancellationToken"/>.</param>
    /// <returns></returns>
    /// <exception cref="AwsProvisioningException"></exception>
    private async Task DeleteRollbackCompleteStackAsync(Stack stack, CancellationToken cancellation)
    {
        using var deadline = CreateStackTransitionDeadline(stack, cancellation);

        try
        {
            await deadline.RunAsync(async token =>
            {
                if (stack.StackStatus == StackStatus.ROLLBACK_COMPLETE)
                {
                    await cloudFormationClient.DeleteStackAsync(new DeleteStackRequest { StackName = stack.StackName }, token).ConfigureAwait(false);
                }

                return await PollUntilNoLongerInProgressAsync(stack, deadline, token).ConfigureAwait(false);
            }).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException and not TimeoutException)
        {
            throw new AwsProvisioningException($"Error removing previous failed stack creation {stack.StackName}: {e.Message}", e);
        }
    }

    /// <summary>
    /// Wait till the stack transitions from an in progress state to a stable state.
    /// </summary>
    /// <param name="stack">The stack to wait for.</param>
    /// <param name="cancellation">A <see cref="CancellationToken"/>.</param>
    /// <returns></returns>
    /// <exception cref="AwsProvisioningException"></exception>
    private async Task<Stack?> WaitForNoLongerInProgressAsync(Stack stack, CancellationToken cancellation)
    {
        using var deadline = CreateStackTransitionDeadline(stack, cancellation);

        try
        {
            return await deadline.RunAsync(token => PollUntilNoLongerInProgressAsync(stack, deadline, token)).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException and not TimeoutException)
        {
            throw new AwsProvisioningException($"Error waiting for stack state change: {e.Message}", e);
        }
    }

    private CloudFormationPollingDeadline CreateStackTransitionDeadline(Stack stack, CancellationToken cancellation)
    {
        return new CloudFormationPollingDeadline(
            cloudFormationResource.Name, "a status not ending in IN_PROGRESS", stack.StackStatus.ToString(CultureInfo.InvariantCulture),
            cloudFormationResource.StackPollingTimeout, cancellation);
    }

    private async Task<Stack?> PollUntilNoLongerInProgressAsync(Stack stack, CloudFormationPollingDeadline deadline, CancellationToken token)
    {
        var start = DateTime.UtcNow.Ticks;
        var currentStack = stack;

        do
        {
            if (currentStack != null && logger.IsEnabled(LogLevel.Information))
            {
                LogWaitingForStateChange(logger, currentStack.StackStatus,
                    TimeSpan.FromTicks(DateTime.UtcNow.Ticks - start).TotalSeconds.ToString("0", CultureInfo.InvariantCulture).PadLeft(3));
            }

            // slopwatch-ignore: SW004 Poll until the existing stack leaves an in-progress state; the SDK has no stack waiter. Duplicate: https://github.com/Aaronontheweb/dotnet-slopwatch/issues/169
            await Task.Delay(StackPollingDelay, token).ConfigureAwait(false);
            currentStack = await FindStackAsync(token).ConfigureAwait(false);
            deadline.LastStatus = currentStack?.StackStatus.ToString(CultureInfo.InvariantCulture) ?? "not found";
        } while (currentStack != null && currentStack.StackStatus.ToString(CultureInfo.InvariantCulture).EndsWith(IN_PROGRESS_SUFFIX, StringComparison.Ordinal));

        return currentStack;
    }

    /// <summary>
    /// Wait for the change set to be created and in success state to begin executing.
    /// </summary>
    /// <param name="changeSetId"></param>
    /// <param name="cancellation">A <see cref="CancellationToken"/>.</param>
    /// <returns></returns>
    /// <exception cref="AwsProvisioningException"></exception>
    private async Task<bool> WaitForChangeSetBeingAvailableAsync(string changeSetId, CancellationToken cancellation)
    {
        using var deadline = new CloudFormationPollingDeadline(
            cloudFormationResource.Name, "change set review completion", "not yet observed",
            cloudFormationResource.StackPollingTimeout, cancellation);

        try
        {
            // slopwatch-ignore: SW004 Slopwatch 0.5.0 attributes the nested polling delay to this outer ConfigureAwait(false); remove after the pinned fix for https://github.com/Aaronontheweb/dotnet-slopwatch/issues/169.
            return await deadline.RunAsync(async token =>
            {
                var request = new DescribeChangeSetRequest { ChangeSetName = changeSetId };

                LogWaitingForChangeSet(logger);
                DescribeChangeSetResponse response;

                do
                {
                    // slopwatch-ignore: SW004 Poll DescribeChangeSet until creation finishes so its status and failure reason can be inspected. Duplicate: https://github.com/Aaronontheweb/dotnet-slopwatch/issues/169
                    await Task.Delay(StackPollingDelay, token).ConfigureAwait(false);
                    response = await cloudFormationClient.DescribeChangeSetAsync(request, token).ConfigureAwait(false);
                    deadline.LastStatus = response.Status.ToString(CultureInfo.InvariantCulture);
                } while (response.Status == ChangeSetStatus.CREATE_IN_PROGRESS || response.Status == ChangeSetStatus.CREATE_PENDING);

                if (response.Status != ChangeSetStatus.FAILED)
                {
                    return true;
                }

                // There is no code returned from CloudFormation to tell if failed because there is no changes so
                // the status reason has to be check for the string.
                if (response.StatusReason?.Contains("The submitted information didn't contain changes", StringComparison.InvariantCultureIgnoreCase) != true)
                {
                    throw new AwsProvisioningException($"Failed to create CloudFormation change set: {response.StatusReason}");
                }

                LogNoChangeSetChanges(logger);

                return false;
            }).ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OperationCanceledException and not TimeoutException)
        {
            throw new AwsProvisioningException($"Error getting status of change set: {e.Message}", e);
        }
    }

    /// <summary>
    /// Wait for the CloudFormation stack to get to a stable state after creating or updating the stack.
    /// </summary>
    /// <param name="minTimeStampForEvents">Minimum timestamp for events.</param>
    /// <param name="cancellationToken">A <see cref="CancellationToken"/>.</param>
    /// <returns></returns>
    private async Task<Stack> WaitStackToCompleteAsync(DateTimeOffset minTimeStampForEvents, CancellationToken cancellationToken)
    {
        using var deadline = new CloudFormationPollingDeadline(
            cloudFormationResource.Name, "stack completion", "not yet observed",
            cloudFormationResource.StackPollingTimeout, cancellationToken);

        // slopwatch-ignore: SW004 Slopwatch 0.5.0 attributes the nested polling delay to this outer ConfigureAwait(false); remove after the pinned fix for https://github.com/Aaronontheweb/dotnet-slopwatch/issues/169.
        return await deadline.RunAsync(async token =>
        {
            var mostRecentEventId = string.Empty;

            if (logger.IsEnabled(LogLevel.Information))
            {
                LogWaitingForStack(logger, cloudFormationResource.Name);
                var waitingMessage = $"... Waiting for CloudFormation stack {cloudFormationResource.Name} to be ready";
                LogSeparator(logger, new string('-', waitingMessage.Length));
            }

            Stack stack;

            do
            {
                // slopwatch-ignore: SW004 Poll for terminal stack status and read intervening stack events; the SDK has no completion waiter. Duplicate: https://github.com/Aaronontheweb/dotnet-slopwatch/issues/169
                await Task.Delay(StackPollingDelay, token).ConfigureAwait(false);

                // If we are in the WaitStackToCompleteAsync then we already know the stack exists.
                var found = await FindStackAsync(token).ConfigureAwait(false);
                stack = found!;
                deadline.LastStatus = stack.StackStatus.ToString(CultureInfo.InvariantCulture);

                var events = await GetLatestEventsAsync(minTimeStampForEvents, mostRecentEventId, token).ConfigureAwait(false);

                if (events.Count > 0)
                {
                    mostRecentEventId = events[0].EventId;
                }

                for (var i = events.Count - 1; i >= 0; i--)
                {
                    if (minTimeStampForEvents < events[i].Timestamp && events[i].Timestamp != null)
                    {
                        minTimeStampForEvents = (DateTimeOffset)events[i].Timestamp!;
                    }

                    if (logger.IsEnabled(LogLevel.Information))
                    {
                        LogStackEvent(logger, FormatStackEvent(events[i]));
                    }
                }
            } while (stack.StackStatus.ToString(CultureInfo.InvariantCulture).EndsWith(IN_PROGRESS_SUFFIX, StringComparison.Ordinal));

            return stack;
        }).ConfigureAwait(false);
    }

    private static string FormatStackEvent(StackEvent stackEvent)
    {
        const int timestampWidth = 20;
        const int logicalResourceWidth = 40;
        const int resourceStatusWidth = 40;
        var line = new StringBuilder();
        line.Append(stackEvent.Timestamp?.ToString("g", CultureInfo.InvariantCulture).PadRight(timestampWidth));
        line.Append(' ');
        line.Append(stackEvent.LogicalResourceId.PadRight(logicalResourceWidth));
        line.Append(' ');
        line.Append(stackEvent.ResourceStatus.ToString(CultureInfo.InvariantCulture).PadRight(resourceStatusWidth));

        if (!stackEvent.ResourceStatus.ToString(CultureInfo.InvariantCulture).EndsWith(IN_PROGRESS_SUFFIX, StringComparison.Ordinal) &&
            !string.IsNullOrEmpty(stackEvent.ResourceStatusReason))
        {
            line.Append(' ');
            line.Append(stackEvent.ResourceStatusReason);
        }

        return line.ToString();
    }

    private async Task<List<StackEvent>> GetLatestEventsAsync(DateTimeOffset minTimeStampForEvents, string mostRecentEventId, CancellationToken cancellationToken)
    {
        var noNewEvents = false;
        var events = new List<StackEvent>();
        DescribeStackEventsResponse? response = null;

        do
        {
            var request = new DescribeStackEventsRequest() { StackName = cloudFormationResource.Name };

            if (response != null)
            {
                request.NextToken = response.NextToken;
            }

            try
            {
                response = await cloudFormationClient.DescribeStackEventsAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception e) when (e is not OperationCanceledException and not TimeoutException)
            {
                throw new AwsProvisioningException($"Error getting events for CloudFormation stack: {e.Message}", e);
            }

            foreach (var evnt in response.StackEvents)
            {
                if (string.Equals(evnt.EventId, mostRecentEventId, StringComparison.Ordinal) || evnt.Timestamp < minTimeStampForEvents)
                {
                    noNewEvents = true;

                    break;
                }

                events.Add(evnt);
            }
        } while (!noNewEvents && !string.IsNullOrEmpty(response.NextToken));

        return events;
    }

    private static string ComputeSha256(string templateBody, IDictionary<string, string> parameters)
    {
        var content = templateBody;

        if (parameters != null)
        {
            content += string.Join(';', parameters.Select(x => x.Key + "=" + x.Value).ToArray());
        }

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(content));

        return Convert.ToHexString(bytes).ToUpperInvariant();
    }

    private async Task<Stack?> FindStackAsync(CancellationToken cancellationToken)
    {
        await foreach (var stack in cloudFormationClient.Paginators.DescribeStacks(new DescribeStacksRequest()).Stacks.WithCancellation(cancellationToken).ConfigureAwait(false))
        {
            if (string.Equals(cloudFormationResource.Name, stack.StackName, StringComparison.Ordinal))
            {
                return stack;
            }
        }

        return null;
    }

    [LoggerMessage(LogLevel.Information, "CloudFormation Template for CloudFormation stack {StackName} has not changed")]
    private static partial void LogTemplateUnchanged(ILogger logger, string stackName);

    [LoggerMessage(LogLevel.Information, "Creating CloudFormation change set.")]
    private static partial void LogCreatingChangeSet(ILogger logger);

    [LoggerMessage(LogLevel.Information, "Executing CloudFormation change set")]
    private static partial void LogExecutingChangeSet(ILogger logger);

    [LoggerMessage(LogLevel.Information, "Initiated CloudFormation stack creation for {Name}")]
    private static partial void LogStackCreation(ILogger logger, string name);

    [LoggerMessage(LogLevel.Information, "Initiated CloudFormation stack update on {Name}")]
    private static partial void LogStackUpdate(ILogger logger, string name);

    [LoggerMessage(LogLevel.Information, "... Waiting for stack's state to change from {CurrentStackStackStatus}: {PadLeft} secs")]
    private static partial void LogWaitingForStateChange(ILogger logger, StackStatus currentStackStackStatus, string padLeft);

    [LoggerMessage(LogLevel.Information, "... Waiting for change set to be reviewed")]
    private static partial void LogWaitingForChangeSet(ILogger logger);

    [LoggerMessage(LogLevel.Information, "No changes detected for change set")]
    private static partial void LogNoChangeSetChanges(ILogger logger);

    [LoggerMessage(LogLevel.Information, "... Waiting for CloudFormation stack {StackName} to be ready")]
    private static partial void LogWaitingForStack(ILogger logger, string stackName);

    [LoggerMessage(LogLevel.Information, "{Separator}")]
    private static partial void LogSeparator(ILogger logger, string separator);

    [LoggerMessage(LogLevel.Information, "{StackEvent}")]
    private static partial void LogStackEvent(ILogger logger, string stackEvent);
}
