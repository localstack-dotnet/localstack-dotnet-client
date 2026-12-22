using JsonSerializer = System.Text.Json.JsonSerializer;
using MessageAttributeValue = Amazon.SimpleNotificationService.Model.MessageAttributeValue;

namespace LocalStack.Client.Functional.Tests.Scenarios.SNS;

public abstract class BaseSnsScenario : BaseScenario
{
    protected BaseSnsScenario(IEmulatorFixture localStackFixture, string configFile = TestConstants.LocalStackConfig,
                              bool useServiceUrl = false) : base(localStackFixture, configFile, useServiceUrl)
    {
        AmazonSimpleNotificationService = GetScenarioClient<IAmazonSimpleNotificationService>();
    }

    protected IAmazonSimpleNotificationService AmazonSimpleNotificationService { get; }

    [Fact]
    public async Task SnsService_Should_Create_A_Sns_Topic_Async()
    {
        var topicName = Guid.NewGuid().ToString();
        CreateTopicResponse createTopicResponse = await CreateSnsTopicAsync(topicName, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, createTopicResponse.HttpStatusCode);

        ListTopicsResponse listTopicsResponse = await AmazonSimpleNotificationService.ListTopicsAsync(TestContext.Current.CancellationToken);
        Topic? snsTopic = listTopicsResponse.Topics?.SingleOrDefault(topic => string.Equals(topic.TopicArn, createTopicResponse.TopicArn, StringComparison.Ordinal));

        Assert.NotNull(snsTopic);
        Assert.EndsWith(topicName, snsTopic.TopicArn, StringComparison.Ordinal);

        await DeleteSnsTopicAsync(createTopicResponse.TopicArn, TestContext.Current.CancellationToken); //Cleanup
    }

    [Fact]
    public async Task SnsService_Should_Delete_A_Sns_Topic_Async()
    {
        var topicName = Guid.NewGuid().ToString();

        CreateTopicResponse createTopicResponse = await CreateSnsTopicAsync(topicName, TestContext.Current.CancellationToken);
        DeleteTopicResponse deleteTopicResponse = await DeleteSnsTopicAsync(createTopicResponse.TopicArn, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, deleteTopicResponse.HttpStatusCode);

        ListTopicsResponse listTopicsResponse = await AmazonSimpleNotificationService.ListTopicsAsync(TestContext.Current.CancellationToken);
        bool hasAny = listTopicsResponse.Topics?.Exists(topic => string.Equals(topic.TopicArn, createTopicResponse.TopicArn, StringComparison.Ordinal)) ?? false;

        Assert.False(hasAny);
    }

    [Fact]
    public async Task SnsService_Should_Send_Publish_A_Message_Async()
    {
        var topicName = Guid.NewGuid().ToString();
        CreateTopicResponse createTopicResponse = await CreateSnsTopicAsync(topicName, TestContext.Current.CancellationToken);

        var jobCreatedEvent = new JobCreatedEvent(423565221, 191, 125522, "Painting Service");
        string serializedObject = JsonSerializer.Serialize(jobCreatedEvent);

        var messageAttributes = new Dictionary<string, MessageAttributeValue>(StringComparer.Ordinal)
        {
            [nameof(jobCreatedEvent.EventName)] = new() { DataType = "String", StringValue = jobCreatedEvent.EventName },
        };

        var publishRequest = new PublishRequest
        {
            Message = serializedObject,
            TopicArn = createTopicResponse.TopicArn,
            Subject = jobCreatedEvent.EventName,
            MessageAttributes = messageAttributes
        };

        PublishResponse publishResponse = await AmazonSimpleNotificationService.PublishAsync(publishRequest, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, publishResponse.HttpStatusCode);

        await DeleteSnsTopicAsync(createTopicResponse.TopicArn, TestContext.Current.CancellationToken); //Cleanup
    }

    [Theory, InlineData("eu-central-1"), InlineData("us-west-1"), InlineData("af-south-1"), InlineData("ap-southeast-1"), InlineData("ca-central-1"),
     InlineData("eu-west-2"), InlineData("sa-east-1")]
    public virtual async Task SnsService_Should_Create_A_Sns_Topic_In_The_Configured_Region_Async(string systemName)
    {
        var sessionReflection = ServiceProvider.GetRequiredService<ISessionReflection>();
        var amazonSimpleNotificationService = ServiceProvider.GetRequiredService<IAmazonSimpleNotificationService>();

        sessionReflection.SetClientRegion((AmazonSimpleNotificationServiceClient)amazonSimpleNotificationService, systemName);
        // The region change keeps the client on the emulator (B26): an explicit endpoint stays and signs for the new region,
        // and a proxy-mode client keeps its proxy. Checked before any request; the egress guard is the second line.
        AssertRoutedToEmulator(amazonSimpleNotificationService);

        if (amazonSimpleNotificationService.Config.ServiceURL is null)
        {
            Assert.Equal(RegionEndpoint.GetBySystemName(systemName), amazonSimpleNotificationService.Config.RegionEndpoint);
        }
        else
        {
            Assert.Equal(systemName, amazonSimpleNotificationService.Config.AuthenticationRegion);
        }

        var topicName = Guid.NewGuid().ToString();
        CreateTopicResponse createTopicResponse = await CreateSnsTopicAsync(topicName, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, createTopicResponse.HttpStatusCode);

        var topicArn = $"arn:aws:sns:{systemName}:000000000000:{topicName}";

        ListTopicsResponse listTopicsResponse = await AmazonSimpleNotificationService.ListTopicsAsync(TestContext.Current.CancellationToken);
        Topic? snsTopic = listTopicsResponse.Topics?.SingleOrDefault(topic => string.Equals(topic.TopicArn, topicArn, StringComparison.Ordinal));

        Assert.NotNull(snsTopic);
        Assert.NotNull(listTopicsResponse.Topics);
        Assert.Single(listTopicsResponse.Topics);

        await DeleteSnsTopicAsync(topicArn, TestContext.Current.CancellationToken); //Cleanup
    }

    protected async Task<CreateTopicResponse> CreateSnsTopicAsync(string topic, CancellationToken cancellationToken = default)
    {
        var createTopicRequest = new CreateTopicRequest(topic);

        CreateTopicResponse createTopicResponse = await AmazonSimpleNotificationService.CreateTopicAsync(createTopicRequest, cancellationToken).ConfigureAwait(false);

        TrackForCleanup(createTopicResponse.TopicArn, () => AmazonSimpleNotificationService.DeleteTopicAsync(new DeleteTopicRequest(createTopicResponse.TopicArn), CancellationToken.None));

        return createTopicResponse;
    }

    protected async Task<DeleteTopicResponse> DeleteSnsTopicAsync(string topic, CancellationToken cancellationToken = default)
    {
        var deleteTopicRequest = new DeleteTopicRequest(topic);

        DeleteTopicResponse deleteTopicResponse = await AmazonSimpleNotificationService.DeleteTopicAsync(deleteTopicRequest, cancellationToken).ConfigureAwait(false);

        UntrackCleanup(topic);

        return deleteTopicResponse;
    }
}
