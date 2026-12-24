namespace LocalStack.Client.Functional.Tests.CloudFormation;

internal sealed partial class CloudFormationProvisioner
{
    private readonly IAmazonCloudFormation _amazonCloudFormation;
    private readonly ILogger _logger;

    public CloudFormationProvisioner(IAmazonCloudFormation amazonCloudFormation, ILogger logger)
    {
        _amazonCloudFormation = amazonCloudFormation;
        _logger = logger;
    }

    internal async Task ConfigureCloudFormationAsync(CloudFormationResource resource, CancellationToken cancellationToken = default)
    {
        try
        {
            await ProcessCloudFormationStackResourceAsync(resource, cancellationToken).ConfigureAwait(false);
            await ProcessCloudFormationTemplateResourceAsync(resource, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception)
        {
            resource.ProvisioningTaskCompletionSource?.TrySetCanceled(exception.CancellationToken);
            throw;
        }
        catch (Exception exception)
        {
            resource.ProvisioningTaskCompletionSource?.TrySetException(exception);
            throw;
        }
    }

    private async Task ProcessCloudFormationStackResourceAsync(CloudFormationResource resource, CancellationToken cancellationToken = default)
    {
        try
        {
            var request = new DescribeStacksRequest { StackName = resource.Name };
            DescribeStacksResponse? response = await _amazonCloudFormation.DescribeStacksAsync(request, cancellationToken).ConfigureAwait(false);

            Stack? stack = response.Stacks?.FirstOrDefault();

            // Capture the CloudFormation stack output parameters on to the Aspire CloudFormation resource. This
            // allows projects that have a reference to the stack have the output parameters applied to the
            // projects IConfiguration.
            if (stack is not null)
            {
                resource.Outputs = stack.Outputs;
            }
        }
        catch (AmazonCloudFormationException exception) when (IsMissingStack(exception))
        {
            // A stack may not exist yet when its template is first applied.
            return;
        }
    }

    internal static bool IsMissingStack(AmazonCloudFormationException exception) =>
        string.Equals(exception.ErrorCode, "ValidationError", StringComparison.Ordinal) &&
        exception.Message.Contains("does not exist", StringComparison.OrdinalIgnoreCase);

    private async Task ProcessCloudFormationTemplateResourceAsync(CloudFormationResource resource, CancellationToken cancellationToken = default)
    {
        var executor = new CloudFormationStackExecutor(_amazonCloudFormation, resource, _logger);
        Stack? stack = await executor.ExecuteTemplateAsync(cancellationToken).ConfigureAwait(false);

        if (stack != null)
        {
            LogOutputCount(_logger, stack.Outputs.Count);

            if (_logger.IsEnabled(LogLevel.Information))
            {
                foreach (Output? output in stack.Outputs)
                {
                    LogOutput(_logger, output.OutputKey, output.OutputValue);
                }
            }

            LogProvisioningComplete(_logger);

            resource.Outputs = stack.Outputs;
            resource.ProvisioningTaskCompletionSource?.TrySetResult();
        }
        else
        {
            throw new AwsProvisioningException("Failed to apply CloudFormation template");
        }
    }

    [LoggerMessage(LogLevel.Information, "CloudFormation stack has {Count} output parameters")]
    private static partial void LogOutputCount(ILogger logger, int count);

    [LoggerMessage(LogLevel.Information, "Output Name: {Name}, Value {Value}")]
    private static partial void LogOutput(ILogger logger, string name, string value);

    [LoggerMessage(LogLevel.Information, "CloudFormation provisioning complete")]
    private static partial void LogProvisioningComplete(ILogger logger);
}
