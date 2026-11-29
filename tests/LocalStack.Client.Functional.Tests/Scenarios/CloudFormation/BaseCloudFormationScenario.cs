namespace LocalStack.Client.Functional.Tests.Scenarios.CloudFormation;

public abstract class BaseCloudFormationScenario : BaseScenario
{
    private static readonly TimeSpan StackDeletionPollInterval = TimeSpan.FromMilliseconds(200);

    protected BaseCloudFormationScenario(IEmulatorFixture localStackFixture, string configFile = TestConstants.LocalStackConfig,
                                         bool useServiceUrl = false) : base(localStackFixture, configFile, useServiceUrl)
    {
        AmazonCloudFormation = GetScenarioClient<IAmazonCloudFormation>();
        AmazonSqs = GetScenarioClient<IAmazonSQS>();
        AmazonSns = GetScenarioClient<IAmazonSimpleNotificationService>();

        var logger = ServiceProvider.GetRequiredService<ILogger<BaseCloudFormationScenario>>();
        CloudFormationProvisioner = new CloudFormationProvisioner(AmazonCloudFormation, logger);
    }

    protected IAmazonCloudFormation AmazonCloudFormation { get; private set; }

    protected IAmazonSQS AmazonSqs { get; private set; }

    protected IAmazonSimpleNotificationService AmazonSns { get; private set; }

    private CloudFormationProvisioner CloudFormationProvisioner { get; }

    [Fact]
    public async Task DescribeStacks_Should_Recognize_The_Backends_Missing_Stack_Response()
    {
        var request = new DescribeStacksRequest { StackName = $"missing-{Guid.NewGuid():N}" };
        AmazonCloudFormationException failure = await Assert.ThrowsAsync<AmazonCloudFormationException>(
            () => AmazonCloudFormation.DescribeStacksAsync(request, TestContext.Current.CancellationToken));

        Assert.Equal("ValidationError", failure.ErrorCode);
        Assert.Contains("does not exist", failure.Message, StringComparison.OrdinalIgnoreCase);
        Assert.True(CloudFormationProvisioner.IsMissingStack(failure), failure.Message);
    }

    [Fact]
    public virtual async Task CloudFormationService_Should_Create_A_CloudFormation_Stack_Async()
    {
        var stackName = $"stack-{Guid.NewGuid():N}";
        const string templatePath = "./Scenarios/CloudFormation/app-resources.template";

        var cloudFormationResource = new CloudFormationResource(stackName, templatePath);
        cloudFormationResource.AddParameter("DefaultVisibilityTimeout", "30");

        // Registered before provisioning so a partially created stack is still torn down.
        TrackForCleanup(stackName, () => DeleteStackAndWaitAsync(
            AmazonCloudFormation, stackName, StackDeletionPollInterval, CloudFormationPollingDeadline.DefaultTimeout, CancellationToken.None));

        await CloudFormationProvisioner.ConfigureCloudFormationAsync(cloudFormationResource, TestContext.Current.CancellationToken);

        DescribeStacksResponse response = await AmazonCloudFormation.DescribeStacksAsync(new DescribeStacksRequest() { StackName = stackName }, TestContext.Current.CancellationToken);
        Stack? stack = response.Stacks[0];

        Assert.NotNull(stack);
        Assert.NotNull(cloudFormationResource.Outputs);
        Assert.NotEmpty(cloudFormationResource.Outputs);
        Assert.Equal(2, cloudFormationResource.Outputs.Count);

        string queueUrl = cloudFormationResource.Outputs.Single(output => string.Equals(output.OutputKey, "ChatMessagesQueueUrl", StringComparison.Ordinal)).OutputValue;
        string snsArn = cloudFormationResource.Outputs.Single(output => string.Equals(output.OutputKey, "ChatTopicArn", StringComparison.Ordinal)).OutputValue;

        GetTopicAttributesResponse topicAttResponse = await AmazonSns.GetTopicAttributesAsync(snsArn, TestContext.Current.CancellationToken);

        if (topicAttResponse.HttpStatusCode == HttpStatusCode.OK)
        {
            Assert.Equal(snsArn, topicAttResponse.Attributes["TopicArn"]);
        }

        GetQueueAttributesResponse queueAttResponse = await AmazonSqs.GetQueueAttributesAsync(queueUrl, ["QueueArn"], TestContext.Current.CancellationToken);

        if (queueAttResponse.HttpStatusCode == HttpStatusCode.OK)
        {
            Assert.NotNull(queueAttResponse.Attributes["QueueArn"]);
        }
    }

    /// <summary>
    /// Deletes the stack and waits until CloudFormation has actually removed it.
    /// </summary>
    /// <remarks>
    /// <c>DeleteStack</c> returns as soon as the request is accepted. The SNS topic and SQS queue the template
    /// owns only disappear once deletion completes, so returning early would leave them in the shared container
    /// for whichever test runs next.
    /// </remarks>
    internal static async Task DeleteStackAndWaitAsync(
        IAmazonCloudFormation client, string stackName, TimeSpan pollInterval, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var deadline = new CloudFormationPollingDeadline(stackName, "DELETE_COMPLETE or stack removal", "not yet observed", timeout, cancellationToken);

        // slopwatch-ignore: SW004 Slopwatch 0.5.0 attributes the nested polling delay to this outer ConfigureAwait(false); remove after the pinned fix for https://github.com/Aaronontheweb/dotnet-slopwatch/issues/169.
        await deadline.RunAsync(async token =>
        {
            await client.DeleteStackAsync(new DeleteStackRequest { StackName = stackName }, token).ConfigureAwait(false);

            while (true)
            {
                try
                {
                    DescribeStacksResponse response =
                        await client.DescribeStacksAsync(new DescribeStacksRequest { StackName = stackName }, token).ConfigureAwait(false);

                    Stack? stack = response.Stacks?.FirstOrDefault();

                    if (stack is null || stack.StackStatus == StackStatus.DELETE_COMPLETE)
                    {
                        return true;
                    }

                    deadline.LastStatus = stack.StackStatus.ToString(CultureInfo.InvariantCulture);
                }
                catch (AmazonCloudFormationException exception) when (CloudFormationProvisioner.IsMissingStack(exception))
                {
                    // Once the stack is fully gone CloudFormation refuses to describe it, which is the success signal.
                    return true;
                }

                // slopwatch-ignore: SW004 Pace DescribeStacks until deletion is observed; the SDK has no deletion waiter. Duplicate: https://github.com/Aaronontheweb/dotnet-slopwatch/issues/169
                await Task.Delay(pollInterval, token).ConfigureAwait(false);
            }
        }).ConfigureAwait(false);
    }
}
