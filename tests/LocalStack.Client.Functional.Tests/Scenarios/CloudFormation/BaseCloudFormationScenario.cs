namespace LocalStack.Client.Functional.Tests.Scenarios.CloudFormation;

public abstract class BaseCloudFormationScenario : BaseScenario
{
    private static readonly TimeSpan StackPollInterval = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan StackTimeout = TimeSpan.FromSeconds(60);

    protected BaseCloudFormationScenario(IEmulatorFixture localStackFixture, string configFile = TestConstants.LocalStackConfig,
                                         bool useServiceUrl = false) : base(localStackFixture, configFile, useServiceUrl)
    {
        AmazonCloudFormation = GetScenarioClient<IAmazonCloudFormation>();
        AmazonSqs = GetScenarioClient<IAmazonSQS>();
        AmazonSns = GetScenarioClient<IAmazonSimpleNotificationService>();
    }

    protected IAmazonCloudFormation AmazonCloudFormation { get; private set; }

    protected IAmazonSQS AmazonSqs { get; private set; }

    protected IAmazonSimpleNotificationService AmazonSns { get; private set; }

    [Fact]
    public virtual async Task CloudFormationService_Should_Create_A_CloudFormation_Stack_Async()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var stackName = $"stack-{Guid.NewGuid():N}";

        // Registered before creation so a partially created stack is still torn down.
        TrackForCleanup(stackName, () => DeleteStackAndWaitAsync(stackName));
        await AmazonCloudFormation.CreateStackAsync(new CreateStackRequest
        {
            StackName = stackName,
            TemplateBody = await File.ReadAllTextAsync("./Scenarios/CloudFormation/app-resources.template", cancellationToken),
            Parameters = [new Parameter { ParameterKey = "DefaultVisibilityTimeout", ParameterValue = "45" }],
        }, cancellationToken);

        Stack? stack = await WaitForStackAsync(stackName, current => current is { } && !current.StackStatus.Value.EndsWith("_IN_PROGRESS", StringComparison.Ordinal),
            cancellationToken);

        Assert.NotNull(stack);
        Assert.Equal(StackStatus.CREATE_COMPLETE, stack.StackStatus);
        Assert.Equal(2, stack.Outputs.Count);
        string queueUrl = stack.Outputs.Single(output => string.Equals(output.OutputKey, "ChatMessagesQueueUrl", StringComparison.Ordinal)).OutputValue;
        string topicArn = stack.Outputs.Single(output => string.Equals(output.OutputKey, "ChatTopicArn", StringComparison.Ordinal)).OutputValue;

        GetTopicAttributesResponse topic = await AmazonSns.GetTopicAttributesAsync(topicArn, cancellationToken);
        Assert.Equal(topicArn, topic.Attributes["TopicArn"]);

        GetQueueAttributesResponse queue = await AmazonSqs.GetQueueAttributesAsync(queueUrl, ["VisibilityTimeout"], cancellationToken);
        Assert.Equal("45", queue.Attributes["VisibilityTimeout"]);
    }

    /// <summary>Deletes the stack and waits until CloudFormation has removed it.</summary>
    /// <remarks>
    /// <c>DeleteStack</c> returns as soon as the request is accepted. The topic and queue the template owns disappear only
    /// once deletion completes, so returning early would leave them in the shared container for the next test.
    /// Teardown runs after a cancelled test too, so it does not take the test's token.
    /// </remarks>
    private async Task DeleteStackAndWaitAsync(string stackName)
    {
        await AmazonCloudFormation.DeleteStackAsync(new DeleteStackRequest { StackName = stackName }, CancellationToken.None).ConfigureAwait(false);
        await WaitForStackAsync(stackName, current => current is null || current.StackStatus == StackStatus.DELETE_COMPLETE, CancellationToken.None).ConfigureAwait(false);
    }

    /// <summary>Polls until <paramref name="reached" /> accepts the stack, which is null when CloudFormation does not list it. The SDK has no stack waiter.</summary>
    private async Task<Stack?> WaitForStackAsync(string stackName, Func<Stack?, bool> reached, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(StackPollInterval);
        long started = TimeProvider.System.GetTimestamp();
        while (true)
        {
            // Listing every stack avoids the error CloudFormation returns for the name of a removed one.
            DescribeStacksResponse response = await AmazonCloudFormation.DescribeStacksAsync(new DescribeStacksRequest(), cancellationToken).ConfigureAwait(false);
            Stack? stack = response.Stacks?.Find(candidate => string.Equals(candidate.StackName, stackName, StringComparison.Ordinal));
            if (reached(stack))
            {
                return stack;
            }

            if (TimeProvider.System.GetElapsedTime(started) > StackTimeout)
            {
                throw new TimeoutException($"Stack '{stackName}' is still {stack?.StackStatus.Value ?? "missing"} after {StackTimeout}.");
            }

            await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
