using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Moq.Protected;
using System.Net.Http;

namespace LocalStack.Client.Functional.Tests.CloudFormation;

public sealed class CloudFormationProvisionerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfigureCloudFormationAsync_PropagatesSdkLookupFailure(bool useCompletionSource)
    {
        const string body = """
            <ErrorResponse xmlns="http://cloudformation.amazonaws.com/doc/2010-05-15/"><Error><Type>Sender</Type><Code>AccessDenied</Code><Message>Access denied</Message></Error><RequestId>test</RequestId></ErrorResponse>
            """;
        var handler = new Mock<HttpMessageHandler>();
        handler.Protected()
               .Setup<Task<HttpResponseMessage>>("SendAsync", ItExpr.IsAny<HttpRequestMessage>(), ItExpr.IsAny<CancellationToken>())
               .ReturnsAsync(() => new HttpResponseMessage(HttpStatusCode.Forbidden)
               {
                   Content = new StringContent(body, Encoding.UTF8, "text/xml")
               });
        using var httpClient = new HttpClient(handler.Object);
        var factory = new Mock<Amazon.Runtime.HttpClientFactory>();
        factory.Setup(x => x.CreateHttpClient(It.IsAny<Amazon.Runtime.IClientConfig>())).Returns(httpClient);
        factory.Setup(x => x.UseSDKHttpClientCaching(It.IsAny<Amazon.Runtime.IClientConfig>())).Returns(false);
        factory.Setup(x => x.DisposeHttpClientsAfterUse(It.IsAny<Amazon.Runtime.IClientConfig>())).Returns(false);
        var config = new AmazonCloudFormationConfig
        {
            ServiceURL = "http://127.0.0.1:1",
            AuthenticationRegion = "us-east-1",
            MaxErrorRetry = 0,
            HttpClientFactory = factory.Object
        };
        using var client = new AmazonCloudFormationClient("test", "test", config);
        var provisioner = new CloudFormationProvisioner(client, NullLogger.Instance);
        var resource = new CloudFormationResource("orders", "unused.template");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        if (useCompletionSource)
        {
            resource.ProvisioningTaskCompletionSource = completion;
        }

        AmazonCloudFormationException thrown = await Assert.ThrowsAsync<AmazonCloudFormationException>(
            () => provisioner.ConfigureCloudFormationAsync(resource, TestContext.Current.CancellationToken));

        Assert.Equal("AccessDenied", thrown.ErrorCode);
        if (useCompletionSource)
        {
            AmazonCloudFormationException? recorded = null;
            try
            {
                await completion.Task.ConfigureAwait(true);
            }
            catch (AmazonCloudFormationException exception)
            {
                recorded = exception;
            }

            Assert.Same(thrown, recorded);
        }
    }

    [Fact]
    public async Task ConfigureCloudFormationAsync_PropagatesOtherValidationError()
    {
        var failure = new AmazonCloudFormationException("Template format error") { ErrorCode = "ValidationError" };
        var client = new Mock<IAmazonCloudFormation>();
        client.Setup(x => x.DescribeStacksAsync(It.IsAny<DescribeStacksRequest>(), It.IsAny<CancellationToken>()))
              .ThrowsAsync(failure);
        var provisioner = new CloudFormationProvisioner(client.Object, NullLogger.Instance);

        AmazonCloudFormationException thrown = await Assert.ThrowsAsync<AmazonCloudFormationException>(
            () => provisioner.ConfigureCloudFormationAsync(new CloudFormationResource("orders", "unused.template"), TestContext.Current.CancellationToken));

        Assert.Same(failure, thrown);
    }

    [Theory]
    [InlineData("Stack with id orders does not exist")]
    [InlineData("The requested stack DOES NOT EXIST in this region.")]
    public async Task ConfigureCloudFormationAsync_CreatesMissingStackAndCompletesProvisioning(string missingStackMessage)
    {
        var client = CreateClient();
        var stack = new Stack
        {
            StackName = "orders",
            StackStatus = StackStatus.CREATE_COMPLETE,
            Outputs = [new Output { OutputKey = "QueueUrl", OutputValue = "local-queue" }]
        };
        var listRequests = 0;
        client.Setup(x => x.DescribeStacksAsync(It.IsAny<DescribeStacksRequest>(), It.IsAny<CancellationToken>()))
              .Returns((DescribeStacksRequest request, CancellationToken _) =>
              {
                  if (request.StackName is not null)
                  {
                      return Task.FromException<DescribeStacksResponse>(new AmazonCloudFormationException(
                          missingStackMessage)
                      { ErrorCode = "ValidationError" });
                  }

                  return Task.FromResult(new DescribeStacksResponse
                  {
                      Stacks = Interlocked.Increment(ref listRequests) == 1 ? [] : [stack]
                  });
              });
        SetupChangeSetCreation(client);
        client.Setup(x => x.DescribeChangeSetAsync(It.IsAny<DescribeChangeSetRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(new DescribeChangeSetResponse { Status = ChangeSetStatus.CREATE_COMPLETE });
        client.Setup(x => x.ExecuteChangeSetAsync(It.IsAny<ExecuteChangeSetRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(new ExecuteChangeSetResponse());
        client.Setup(x => x.DescribeStackEventsAsync(It.IsAny<DescribeStackEventsRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(new DescribeStackEventsResponse { StackEvents = [] });
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resource = new CloudFormationResource("orders", "./Scenarios/CloudFormation/app-resources.template")
        {
            StackPollingInterval = 0,
            ProvisioningTaskCompletionSource = completion
        };
        var provisioner = new CloudFormationProvisioner(client.Object, NullLogger.Instance);

        await provisioner.ConfigureCloudFormationAsync(resource, TestContext.Current.CancellationToken);

        Assert.True(completion.Task.IsCompletedSuccessfully);
        Output output = Assert.Single(Assert.IsAssignableFrom<IList<Output>>(resource.Outputs));
        Assert.Equal("QueueUrl", output.OutputKey);
        Assert.Equal("local-queue", output.OutputValue);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConfigureCloudFormationAsync_PropagatesTemplateReadFailure(bool useCompletionSource)
    {
        var client = CreateClient();
        client.Setup(x => x.DescribeStacksAsync(It.IsAny<DescribeStacksRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(new DescribeStacksResponse { Stacks = [] });
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resource = new CloudFormationResource("orders", "unused.template");
        if (useCompletionSource)
        {
            resource.ProvisioningTaskCompletionSource = completion;
        }

        var provisioner = new CloudFormationProvisioner(client.Object, NullLogger.Instance);
        FileNotFoundException thrown = await Assert.ThrowsAsync<FileNotFoundException>(
            () => provisioner.ConfigureCloudFormationAsync(resource, TestContext.Current.CancellationToken));

        if (useCompletionSource)
        {
            FileNotFoundException? recorded = null;
            try
            {
                await completion.Task.ConfigureAwait(true);
            }
            catch (FileNotFoundException exception)
            {
                recorded = exception;
            }

            Assert.Same(thrown, recorded);
        }
    }

    [Fact]
    public async Task ConfigureCloudFormationAsync_TimesOutPendingChangeSetLookup()
    {
        var client = CreateClient();
        client.Setup(x => x.DescribeStacksAsync(It.IsAny<DescribeStacksRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(new DescribeStacksResponse { Stacks = [] });
        SetupChangeSetCreation(client);
        var changeSetRequests = 0;
        client.Setup(x => x.DescribeChangeSetAsync(It.IsAny<DescribeChangeSetRequest>(), It.IsAny<CancellationToken>()))
              .Returns((DescribeChangeSetRequest _, CancellationToken token) =>
                  Interlocked.Increment(ref changeSetRequests) == 1
                      ? Task.FromResult(new DescribeChangeSetResponse { Status = ChangeSetStatus.CREATE_IN_PROGRESS })
                      : WaitForCancellationAsync<DescribeChangeSetResponse>(token));

        var provisioner = new CloudFormationProvisioner(client.Object, NullLogger.Instance);
        CloudFormationResource resource = CreateResource("./Scenarios/CloudFormation/app-resources.template");

        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(() => provisioner.ConfigureCloudFormationAsync(resource, TestContext.Current.CancellationToken));

        AssertTimeout(exception, "change set", "CREATE_IN_PROGRESS");
    }

    [Fact]
    public async Task ConfigureCloudFormationAsync_TimesOutPendingPaginatedStackEvents()
    {
        var client = CreateClient();
        var listRequests = 0;
        client.Setup(x => x.DescribeStacksAsync(It.IsAny<DescribeStacksRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync((DescribeStacksRequest request, CancellationToken _) =>
                  request.StackName is not null || Interlocked.Increment(ref listRequests) == 1
                      ? new DescribeStacksResponse { Stacks = [] }
                      : new DescribeStacksResponse { Stacks = [new Stack { StackName = "orders", StackStatus = StackStatus.CREATE_IN_PROGRESS }] });
        SetupChangeSetCreation(client);
        client.Setup(x => x.DescribeChangeSetAsync(It.IsAny<DescribeChangeSetRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(new DescribeChangeSetResponse { Status = ChangeSetStatus.CREATE_COMPLETE });
        client.Setup(x => x.ExecuteChangeSetAsync(It.IsAny<ExecuteChangeSetRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(new ExecuteChangeSetResponse());
        client.Setup(x => x.DescribeStackEventsAsync(It.IsAny<DescribeStackEventsRequest>(), It.IsAny<CancellationToken>()))
              .Returns((DescribeStackEventsRequest request, CancellationToken token) =>
                  request.NextToken is null
                      ? Task.FromResult(new DescribeStackEventsResponse { StackEvents = [], NextToken = "page-2" })
                      : WaitForCancellationAsync<DescribeStackEventsResponse>(token));

        var provisioner = new CloudFormationProvisioner(client.Object, NullLogger.Instance);

        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(
            () => provisioner.ConfigureCloudFormationAsync(CreateResource("./Scenarios/CloudFormation/app-resources.template"), TestContext.Current.CancellationToken));

        AssertTimeout(exception, "stack completion", "CREATE_IN_PROGRESS");
    }

    [Fact]
    public async Task CloudFormationScenario_TimesOutPendingDeletionLookup()
    {
        var client = CreateClient();
        client.Setup(x => x.DeleteStackAsync(It.IsAny<DeleteStackRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(new DeleteStackResponse());
        var describeRequests = 0;
        client.Setup(x => x.DescribeStacksAsync(It.IsAny<DescribeStacksRequest>(), It.IsAny<CancellationToken>()))
              .Returns((DescribeStacksRequest _, CancellationToken token) =>
                  Interlocked.Increment(ref describeRequests) == 1
                      ? Task.FromResult(new DescribeStacksResponse
                      {
                          Stacks = [new Stack { StackName = "orders", StackStatus = StackStatus.DELETE_IN_PROGRESS }]
                      })
                      : WaitForCancellationAsync<DescribeStacksResponse>(token));

        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(
            () => Scenarios.CloudFormation.BaseCloudFormationScenario.DeleteStackAndWaitAsync(
                client.Object, "orders", TimeSpan.Zero, TimeSpan.FromMilliseconds(100), CancellationToken.None));

        AssertTimeout(exception, "DELETE_COMPLETE", "DELETE_IN_PROGRESS");
    }

    [Fact]
    public async Task CloudFormationScenario_RejectsInfiniteDeletionTimeout()
    {
        var client = new Mock<IAmazonCloudFormation>();
        client.Setup(x => x.DeleteStackAsync(It.IsAny<DeleteStackRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(new DeleteStackResponse());
        client.Setup(x => x.DescribeStacksAsync(It.IsAny<DescribeStacksRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(new DescribeStacksResponse { Stacks = [] });

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => Scenarios.CloudFormation.BaseCloudFormationScenario.DeleteStackAndWaitAsync(
                client.Object, "orders", TimeSpan.Zero, Timeout.InfiniteTimeSpan, CancellationToken.None));
    }

    [Fact]
    public async Task CloudFormationScenario_TimesOutPendingDeleteRequest()
    {
        var client = CreateClient();
        client.Setup(x => x.DeleteStackAsync(It.IsAny<DeleteStackRequest>(), It.IsAny<CancellationToken>()))
              .Returns((DeleteStackRequest _, CancellationToken token) => WaitForCancellationAsync<DeleteStackResponse>(token));

        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(
            () => Scenarios.CloudFormation.BaseCloudFormationScenario.DeleteStackAndWaitAsync(
                client.Object, "orders", TimeSpan.Zero, TimeSpan.FromMilliseconds(100), CancellationToken.None));

        AssertTimeout(exception, "DELETE_COMPLETE", "not yet observed");
    }

    [Fact]
    public async Task ConfigureCloudFormationAsync_TimesOutPendingRollbackLookup()
    {
        var client = CreateClient();
        SetupRollbackPolling(client, WaitForCancellationAsync<DescribeStacksResponse>);

        var provisioner = new CloudFormationProvisioner(client.Object, NullLogger.Instance);
        CloudFormationResource resource = CreateResource("unused.template");

        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(() => provisioner.ConfigureCloudFormationAsync(resource, TestContext.Current.CancellationToken));

        AssertTimeout(exception, "a status not ending in IN_PROGRESS", "ROLLBACK_IN_PROGRESS");
    }

    [Fact]
    public async Task ConfigureCloudFormationAsync_RecordsTimeoutOnProvisioningTask()
    {
        var client = CreateClient();
        SetupRollbackPolling(client, WaitForCancellationAsync<DescribeStacksResponse>);
        var provisioner = new CloudFormationProvisioner(client.Object, NullLogger.Instance);
        CloudFormationResource resource = CreateResource("unused.template");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        resource.ProvisioningTaskCompletionSource = completion;

        TimeoutException thrown = await Assert.ThrowsAsync<TimeoutException>(() => provisioner.ConfigureCloudFormationAsync(resource, TestContext.Current.CancellationToken));
        TimeoutException? recorded = null;
        try
        {
            await completion.Task.ConfigureAwait(true);
        }
        catch (TimeoutException exception)
        {
            recorded = exception;
        }

        Assert.Same(thrown, recorded);
    }

    [Fact]
    public async Task ConfigureCloudFormationAsync_RecordsTimeoutAfterMissingStackLookup()
    {
        var client = CreateClient();
        client.Setup(x => x.DescribeStacksAsync(It.IsAny<DescribeStacksRequest>(), It.IsAny<CancellationToken>()))
              .Returns((DescribeStacksRequest request, CancellationToken _) =>
                  request.StackName is null
                      ? Task.FromResult(new DescribeStacksResponse { Stacks = [] })
                      : Task.FromException<DescribeStacksResponse>(
                          new AmazonCloudFormationException($"Stack with id {request.StackName} does not exist") { ErrorCode = "ValidationError" }));
        SetupChangeSetCreation(client);
        client.Setup(x => x.DescribeChangeSetAsync(It.IsAny<DescribeChangeSetRequest>(), It.IsAny<CancellationToken>()))
              .Returns((DescribeChangeSetRequest _, CancellationToken token) => WaitForCancellationAsync<DescribeChangeSetResponse>(token));
        var provisioner = new CloudFormationProvisioner(client.Object, NullLogger.Instance);
        CloudFormationResource resource = CreateResource("./Scenarios/CloudFormation/app-resources.template");
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        resource.ProvisioningTaskCompletionSource = completion;

        TimeoutException thrown = await Assert.ThrowsAsync<TimeoutException>(() => provisioner.ConfigureCloudFormationAsync(resource, TestContext.Current.CancellationToken));
        Exception? recorded = null;
        try
        {
            await completion.Task.ConfigureAwait(true);
        }
        catch (TimeoutException exception)
        {
            recorded = exception;
        }
        catch (AmazonCloudFormationException exception)
        {
            recorded = exception;
        }

        Assert.Same(thrown, recorded);
    }

    [Fact]
    public async Task ConfigureCloudFormationAsync_TimesOutPendingRollbackDeletion()
    {
        var client = CreateClient();
        var stack = new Stack { StackName = "orders", StackStatus = StackStatus.ROLLBACK_COMPLETE };
        client.Setup(x => x.DescribeStacksAsync(It.IsAny<DescribeStacksRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(new DescribeStacksResponse { Stacks = [stack] });
        client.Setup(x => x.DeleteStackAsync(It.IsAny<DeleteStackRequest>(), It.IsAny<CancellationToken>()))
              .Returns((DeleteStackRequest _, CancellationToken token) => WaitForCancellationAsync<DeleteStackResponse>(token));

        var provisioner = new CloudFormationProvisioner(client.Object, NullLogger.Instance);

        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(
            () => provisioner.ConfigureCloudFormationAsync(CreateResource("unused.template"), TestContext.Current.CancellationToken));

        AssertTimeout(exception, "a status not ending in IN_PROGRESS", "ROLLBACK_COMPLETE");
    }

    [Fact]
    public async Task ConfigureCloudFormationAsync_TimesOutDuringRollbackPollDelay()
    {
        var client = CreateClient();
        SetupRollbackPolling(client, _ => Task.FromException<DescribeStacksResponse>(
            new System.InvalidOperationException("The lookup ran after the deadline.")));
        var provisioner = new CloudFormationProvisioner(client.Object, NullLogger.Instance);
        CloudFormationResource resource = CreateResource("unused.template");
        resource.StackPollingInterval = 3;

        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(() => provisioner.ConfigureCloudFormationAsync(resource, TestContext.Current.CancellationToken));

        AssertTimeout(exception, "a status not ending in IN_PROGRESS", "ROLLBACK_IN_PROGRESS");
    }

    [Fact]
    public async Task ConfigureCloudFormationAsync_PropagatesCancellationDuringPendingRollbackLookup()
    {
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var client = CreateClient();
        SetupRollbackPolling(client, token =>
        {
            requestStarted.TrySetResult();
            return WaitForCancellationAsync<DescribeStacksResponse>(token);
        });

        using var cancellation = new CancellationTokenSource();
        var provisioner = new CloudFormationProvisioner(client.Object, NullLogger.Instance);
        CloudFormationResource resource = CreateResource("unused.template");
        resource.StackPollingTimeout = TimeSpan.FromSeconds(10);
        Task provisioning = provisioner.ConfigureCloudFormationAsync(resource, cancellation.Token);

        await requestStarted.Task.ConfigureAwait(true);
        await cancellation.CancelAsync();

        OperationCanceledException? exception = null;
        try
        {
            await provisioning.ConfigureAwait(true);
        }
        catch (OperationCanceledException caught)
        {
            exception = caught;
        }

        Assert.NotNull(exception);
        Assert.True(exception.CancellationToken.IsCancellationRequested);
    }

    [Fact]
    public async Task ConfigureCloudFormationAsync_PropagatesCallerCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        var client = new Mock<IAmazonCloudFormation>();
        client.Setup(x => x.DescribeStacksAsync(It.IsAny<DescribeStacksRequest>(), It.IsAny<CancellationToken>()))
              .Returns(Task.FromCanceled<DescribeStacksResponse>(cancellation.Token));

        var provisioner = new CloudFormationProvisioner(client.Object, NullLogger.Instance);
        var resource = new CloudFormationResource("orders", "unused.template");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provisioner.ConfigureCloudFormationAsync(resource, cancellation.Token));
    }

    private static void AssertTimeout(TimeoutException exception, string awaitedStatus, string lastStatus)
    {
        Assert.Contains("orders", exception.Message, StringComparison.Ordinal);
        Assert.Contains(awaitedStatus, exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(lastStatus, exception.Message, StringComparison.Ordinal);
        Assert.Contains("00:00:00.1000000", exception.Message, StringComparison.Ordinal);
    }

    private static Mock<AmazonCloudFormationClient> CreateClient()
    {
        var config = new AmazonCloudFormationConfig { ServiceURL = "http://127.0.0.1:1", AuthenticationRegion = "us-east-1" };
        return new Mock<AmazonCloudFormationClient>("test", "test", config) { CallBase = true };
    }

    private static CloudFormationResource CreateResource(string templatePath)
    {
        return new CloudFormationResource("orders", templatePath)
        {
            StackPollingInterval = 0,
            StackPollingTimeout = TimeSpan.FromMilliseconds(100)
        };
    }

    private static void SetupChangeSetCreation(Mock<AmazonCloudFormationClient> client)
    {
        client.Setup(x => x.CreateChangeSetAsync(It.IsAny<CreateChangeSetRequest>(), It.IsAny<CancellationToken>()))
              .ReturnsAsync(new CreateChangeSetResponse { Id = "arn:aws:cloudformation:us-east-1:123456789012:changeSet/change-set-1" });
    }

    private static void SetupRollbackPolling(
        Mock<AmazonCloudFormationClient> client, Func<CancellationToken, Task<DescribeStacksResponse>> waitForRequest)
    {
        var stack = new Stack { StackName = "orders", StackStatus = StackStatus.ROLLBACK_IN_PROGRESS };
        var response = new DescribeStacksResponse { Stacks = [stack] };
        var listRequests = 0;
        client.Setup(x => x.DescribeStacksAsync(It.IsAny<DescribeStacksRequest>(), It.IsAny<CancellationToken>()))
              .Returns((DescribeStacksRequest request, CancellationToken token) =>
                  request.StackName is not null || Interlocked.Increment(ref listRequests) == 1
                      ? Task.FromResult(response)
                      : waitForRequest(token));
    }

    private static async Task<T> WaitForCancellationAsync<T>(CancellationToken token)
    {
        if (!token.CanBeCanceled)
        {
            throw new System.InvalidOperationException("The polling request was not given a cancellation token.");
        }

        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var safety = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        using CancellationTokenRegistration requestRegistration = token.Register(() => completion.TrySetCanceled(token));
        using CancellationTokenRegistration safetyRegistration =
            safety.Token.Register(() => completion.TrySetException(new System.InvalidOperationException("The polling request did not receive cancellation.")));

        return await completion.Task.ConfigureAwait(false);
    }
}
