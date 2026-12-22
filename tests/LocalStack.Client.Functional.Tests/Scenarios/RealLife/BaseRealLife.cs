using MessageAttributeValue = Amazon.SimpleNotificationService.Model.MessageAttributeValue;

namespace LocalStack.Client.Functional.Tests.Scenarios.RealLife;

public abstract class BaseRealLife : BaseScenario
{
    protected BaseRealLife(IEmulatorFixture localStackFixture, string configFile = TestConstants.LocalStackConfig, bool useServiceUrl = false)
        : base(localStackFixture, configFile, useServiceUrl)
    {
        AmazonSimpleNotificationService = GetScenarioClient<IAmazonSimpleNotificationService>();
        AmazonSqs = GetScenarioClient<IAmazonSQS>();
    }

    protected IAmazonSimpleNotificationService AmazonSimpleNotificationService { get; set; }

    protected IAmazonSQS AmazonSqs { get; set; }

    [Fact]
    public virtual async Task
        Should_Create_A_SNS_Topic_And_SQS_Queue_Then_Subscribe_To_The_Topic_Using_SQS_Then_Publish_A_Message_To_Topic_And_Read_It_From_The_Queue_Async()
    {
        var topicName = Guid.NewGuid().ToString();
        var queueName = Guid.NewGuid().ToString();
        var jobCreatedEvent = new JobCreatedEvent(423565221, 191, 125522, "Painting Service");

        var createTopicRequest = new CreateTopicRequest(topicName);
        CreateTopicResponse createTopicResponse = await AmazonSimpleNotificationService.CreateTopicAsync(createTopicRequest, TestContext.Current.CancellationToken);

        TrackForCleanup(createTopicResponse.TopicArn, () => AmazonSimpleNotificationService.DeleteTopicAsync(new DeleteTopicRequest(createTopicResponse.TopicArn)));

        Assert.Equal(HttpStatusCode.OK, createTopicResponse.HttpStatusCode);

        var createQueueRequest = new CreateQueueRequest(queueName);
        CreateQueueResponse createQueueResponse = await AmazonSqs.CreateQueueAsync(createQueueRequest, TestContext.Current.CancellationToken);

        TrackForCleanup(createQueueResponse.QueueUrl, () => AmazonSqs.DeleteQueueAsync(new DeleteQueueRequest(createQueueResponse.QueueUrl)));

        Assert.Equal(HttpStatusCode.OK, createQueueResponse.HttpStatusCode);

        const string queueArnAttribute = "QueueArn";
        var getQueueAttributesRequest = new GetQueueAttributesRequest(createQueueResponse.QueueUrl, new List<string> { queueArnAttribute });
        GetQueueAttributesResponse getQueueAttributesResponse = await AmazonSqs.GetQueueAttributesAsync(getQueueAttributesRequest, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, getQueueAttributesResponse.HttpStatusCode);

        string queueArn = getQueueAttributesResponse.Attributes[queueArnAttribute];

        var subscribeRequest = new SubscribeRequest(createTopicResponse.TopicArn, "sqs", queueArn);
        SubscribeResponse subscribeResponse = await AmazonSimpleNotificationService.SubscribeAsync(subscribeRequest, TestContext.Current.CancellationToken);

        // Registered after the topic and queue so teardown removes it first - LIFO.
        TrackForCleanup(subscribeResponse.SubscriptionArn,
                        () => AmazonSimpleNotificationService.UnsubscribeAsync(new UnsubscribeRequest(subscribeResponse.SubscriptionArn)));

        Assert.Equal(HttpStatusCode.OK, subscribeResponse.HttpStatusCode);

        PublishResponse publishResponse = await PublishJobCreatedEventAsync(createTopicResponse.TopicArn, jobCreatedEvent, TestContext.Current.CancellationToken);
        await AssertJobCreatedEventReceivedAsync(createQueueResponse.QueueUrl, publishResponse.MessageId, jobCreatedEvent, TestContext.Current.CancellationToken);
    }

    private async Task<PublishResponse> PublishJobCreatedEventAsync(string topicArn, JobCreatedEvent jobCreatedEvent, CancellationToken cancellationToken)
    {
        string serializedObject = JsonConvert.SerializeObject(jobCreatedEvent);
        var messageAttributes = new Dictionary<string, MessageAttributeValue>(StringComparer.Ordinal)
        {
            { nameof(jobCreatedEvent.EventName), new MessageAttributeValue { DataType = "String", StringValue = jobCreatedEvent.EventName } },
        };

        var publishRequest = new PublishRequest
        {
            Message = serializedObject,
            TopicArn = topicArn,
            Subject = jobCreatedEvent.EventName,
            MessageAttributes = messageAttributes
        };

        PublishResponse publishResponse = await AmazonSimpleNotificationService.PublishAsync(publishRequest, cancellationToken).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, publishResponse.HttpStatusCode);

        return publishResponse;
    }

    private async Task AssertJobCreatedEventReceivedAsync(string queueUrl, string? expectedMessageId, JobCreatedEvent jobCreatedEvent, CancellationToken cancellationToken)
    {
        var receiveMessageRequest = new ReceiveMessageRequest(queueUrl) { WaitTimeSeconds = 20 };
        ReceiveMessageResponse receiveMessageResponse = await AmazonSqs.ReceiveMessageAsync(receiveMessageRequest, cancellationToken).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, receiveMessageResponse.HttpStatusCode);

        Assert.NotNull(receiveMessageResponse.Messages);
        var received = Assert.Single(receiveMessageResponse.Messages);
        var notification = Newtonsoft.Json.Linq.JObject.Parse(received.Body);
        string? messageId = (string?)notification["MessageId"];
        Assert.NotNull(messageId);
        Assert.Equal(expectedMessageId, messageId);
        string? payload = (string?)notification["Message"];
        Assert.NotNull(payload);
        JobCreatedEvent? sqsJobCreatedEvent = JsonConvert.DeserializeObject<JobCreatedEvent>(payload);

        Assert.NotNull(sqsJobCreatedEvent);
        Assert.Equal(jobCreatedEvent.EventName, sqsJobCreatedEvent.EventName);
        Assert.Equal(jobCreatedEvent.Description, sqsJobCreatedEvent.Description);
        Assert.Equal(jobCreatedEvent.JobId, sqsJobCreatedEvent.JobId);
        Assert.Equal(jobCreatedEvent.ServiceId, sqsJobCreatedEvent.ServiceId);
        Assert.Equal(jobCreatedEvent.UserId, sqsJobCreatedEvent.UserId);
    }
}
