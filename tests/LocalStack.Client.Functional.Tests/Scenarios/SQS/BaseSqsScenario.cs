using JsonSerializer = System.Text.Json.JsonSerializer;

namespace LocalStack.Client.Functional.Tests.Scenarios.SQS;

public abstract class BaseSqsScenario : BaseScenario
{
    protected const string TestDlQueueName = "ArmutLocalStack-Test-DLQ.fifo";
    protected const string TestQueueName = "ArmutLocalStack-Test.fifo";

    protected BaseSqsScenario(IEmulatorFixture localStackFixture, string configFile = TestConstants.LocalStackConfig,
                              bool useServiceUrl = false) : base(localStackFixture, configFile, useServiceUrl)
    {
        AmazonSqs = GetScenarioClient<IAmazonSQS>();
    }

    protected IAmazonSQS AmazonSqs { get; set; }

    [Fact]
    public virtual async Task AmazonSqsService_Should_Create_A_Queue_Async()
    {
        var guid = Guid.NewGuid();
        var queueName = $"{guid}.fifo";
        var dlQueueName = $"{guid}-DLQ.fifo";

        CreateQueueResponse createQueueResponse = await CreateFifoQueueWithRedriveAsync(queueName, dlQueueName, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, createQueueResponse.HttpStatusCode);
    }

    [Fact]
    public virtual async Task AmazonSqsService_Should_Delete_A_Queue_Async()
    {
        var guid = Guid.NewGuid();
        var queueName = $"{guid}.fifo";
        var dlQueueName = $"{guid}-DLQ.fifo";

        CreateQueueResponse createQueueResponse = await CreateFifoQueueWithRedriveAsync(queueName, dlQueueName, TestContext.Current.CancellationToken);
        DeleteQueueResponse deleteQueueResponse = await DeleteQueueAsync(createQueueResponse.QueueUrl, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, deleteQueueResponse.HttpStatusCode);
    }

    [Fact]
    public virtual async Task AmazonSqsService_Should_Send_A_Message_To_A_Queue_Async()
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
            MessageBody = serializedModel,
        };

        SendMessageResponse messageResponse = await AmazonSqs.SendMessageAsync(sendMessageRequest, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, messageResponse.HttpStatusCode);
    }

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

    protected async Task<CreateQueueResponse> CreateFifoQueueWithRedriveAsync(string? queueName = null, string? dlQueueName = null, CancellationToken cancellationToken = default)
    {
        var createDlqRequest = new CreateQueueRequest
        {
            QueueName = dlQueueName ?? TestDlQueueName, Attributes = new Dictionary<string, string>(StringComparer.Ordinal) { { "FifoQueue", "true" }, },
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
            QueueName = queueName ?? TestQueueName,
            Attributes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                { "FifoQueue", "true" }, { "RedrivePolicy", JsonSerializer.Serialize(redrivePolicy) },
            },
        };

        CreateQueueResponse createFifoQueueResponse = await AmazonSqs.CreateQueueAsync(createQueueRequest, cancellationToken).ConfigureAwait(false);

        TrackForCleanup(createFifoQueueResponse.QueueUrl, () => AmazonSqs.DeleteQueueAsync(new DeleteQueueRequest(createFifoQueueResponse.QueueUrl), CancellationToken.None));

        return createFifoQueueResponse;
    }

    protected async Task<CreateQueueResponse> CreateQueueAsync(string? queueName = null, CancellationToken cancellationToken = default)
    {
        var createQueueRequest = new CreateQueueRequest(queueName ?? TestQueueName);

        CreateQueueResponse createQueueResponse = await AmazonSqs.CreateQueueAsync(createQueueRequest, cancellationToken).ConfigureAwait(false);

        TrackForCleanup(createQueueResponse.QueueUrl, () => AmazonSqs.DeleteQueueAsync(new DeleteQueueRequest(createQueueResponse.QueueUrl), CancellationToken.None));

        return createQueueResponse;
    }

    // slopwatch-ignore: SW002 The SQS SDK returns and accepts queue URLs as strings; remove if its contract changes.
    [SuppressMessage("Design", "CA1054:URI-like parameters should not be strings", Justification = "The SQS SDK returns and accepts queue URLs as strings.")]
    protected async Task<DeleteQueueResponse> DeleteQueueAsync(string queueUrl, CancellationToken cancellationToken = default)
    {
        var deleteQueueRequest = new DeleteQueueRequest(queueUrl);

        DeleteQueueResponse deleteQueueResponse = await AmazonSqs.DeleteQueueAsync(deleteQueueRequest, cancellationToken).ConfigureAwait(false);

        UntrackCleanup(queueUrl);

        return deleteQueueResponse;
    }
}
