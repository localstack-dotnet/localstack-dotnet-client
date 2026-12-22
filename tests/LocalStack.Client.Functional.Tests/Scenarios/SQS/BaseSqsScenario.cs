using JsonSerializer = System.Text.Json.JsonSerializer;

namespace LocalStack.Client.Functional.Tests.Scenarios.SQS;

public abstract class BaseSqsScenario : BaseScenario
{
    protected BaseSqsScenario(IEmulatorFixture localStackFixture, string configFile = TestConstants.LocalStackConfig,
                              bool useServiceUrl = false) : base(localStackFixture, configFile, useServiceUrl)
    {
        AmazonSqs = GetScenarioClient<IAmazonSQS>();
    }

    protected IAmazonSQS AmazonSqs { get; set; }

    [Fact]
    public virtual async Task AmazonSqsService_Should_Receive_Messages_From_A_Queue_Async()
    {
        var guid = Guid.NewGuid();
        var queueName = $"{guid}.fifo";
        var dlQueueName = $"{guid}-DLQ.fifo";

        CreateQueueResponse createQueueResponse = await CreateFifoQueueWithRedriveAsync(queueName, dlQueueName, TestContext.Current.CancellationToken);

        var commentModel = new Fixture().Create<CommentModel>();
        string serializedModel = JsonSerializer.Serialize(commentModel);

        var sendMessageRequest = new SendMessageRequest
        {
            QueueUrl = createQueueResponse.QueueUrl,
            MessageGroupId = commentModel.MovieId.ToString(),
            MessageDeduplicationId = Guid.NewGuid().ToString(),
            MessageBody = serializedModel
        };

        await AmazonSqs.SendMessageAsync(sendMessageRequest, TestContext.Current.CancellationToken);

        var req = new ReceiveMessageRequest { MaxNumberOfMessages = 1, QueueUrl = createQueueResponse.QueueUrl };

        ReceiveMessageResponse receiveMessages = await AmazonSqs.ReceiveMessageAsync(req, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, receiveMessages.HttpStatusCode);

        Message? currentMessage = receiveMessages.Messages.FirstOrDefault();
        Assert.NotNull(currentMessage);

        var deserializedComment = JsonSerializer.Deserialize<CommentModel>(currentMessage.Body);
        Assert.NotNull(deserializedComment);
        Assert.True(commentModel.DeepEquals(deserializedComment));
    }

    protected async Task<CreateQueueResponse> CreateFifoQueueWithRedriveAsync(string queueName, string dlQueueName, CancellationToken cancellationToken)
    {
        var createDlqRequest = new CreateQueueRequest
        {
            QueueName = dlQueueName, Attributes = new Dictionary<string, string>(StringComparer.Ordinal) { { "FifoQueue", "true" }, },
        };

        CreateQueueResponse createDlqResult = await AmazonSqs.CreateQueueAsync(createDlqRequest, cancellationToken).ConfigureAwait(false);

        TrackForCleanup(createDlqResult.QueueUrl, () => AmazonSqs.DeleteQueueAsync(new DeleteQueueRequest(createDlqResult.QueueUrl), CancellationToken.None));

        GetQueueAttributesResponse attributes = await AmazonSqs.GetQueueAttributesAsync(new GetQueueAttributesRequest
                                                               {
                                                                   QueueUrl = createDlqResult.QueueUrl,
                                                                   AttributeNames = new List<string> { "QueueArn" },
                                                               }, cancellationToken).ConfigureAwait(false);

        var redrivePolicy = new { maxReceiveCount = "1", deadLetterTargetArn = attributes.Attributes["QueueArn"] };

        var createQueueRequest = new CreateQueueRequest
        {
            QueueName = queueName,
            Attributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "FifoQueue", "true" }, { "RedrivePolicy", JsonSerializer.Serialize(redrivePolicy) },
            },
        };

        CreateQueueResponse createFifoQueueResponse = await AmazonSqs.CreateQueueAsync(createQueueRequest, cancellationToken).ConfigureAwait(false);

        TrackForCleanup(createFifoQueueResponse.QueueUrl, () => AmazonSqs.DeleteQueueAsync(new DeleteQueueRequest(createFifoQueueResponse.QueueUrl), CancellationToken.None));

        return createFifoQueueResponse;
    }
}
