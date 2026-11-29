using System.Net.Http;
using Amazon.Runtime;
using Amazon.Runtime.Endpoints;
using LocalStack.Client.Options;

namespace LocalStack.Client.Functional.Tests.Fixtures;

/// <summary>
/// Proves the egress guard offline. Each request goes to a stub transport that records it and fails at once, so no test here
/// opens a network connection even if the guard were missing.
/// </summary>
// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
public sealed class EmulatorEgressGuardTests
{
    private const string RegionalSnsHost = "sns.ap-southeast-1.amazonaws.com";

    [Fact]
    public void SetClientRegion_Should_Move_A_Service_Url_Client_To_The_Regional_Aws_Host()
    {
        // Without the guard, this is where the configured-region scenario's request would go; resolved offline, nothing is sent.
        using AmazonServiceClient client = CreateServiceUrlSnsClient();
        new Utils.SessionReflection().SetClientRegion(client, "ap-southeast-1");

        Amazon.Runtime.Endpoints.Endpoint endpoint = client.Config.DetermineServiceOperationEndpoint(new ServiceOperationEndpointParameters(new CreateTopicRequest { Name = "egress" }));

        Assert.Null(client.Config.ServiceURL);
        Assert.True(string.IsNullOrEmpty(client.Config.ProxyHost));
        Assert.Equal(RegionalSnsHost, new Uri(endpoint.URL).Host);
    }

    [Fact]
    public async Task Guard_Should_Stop_A_Request_To_A_Non_Emulator_Host_Before_Sending()
    {
        using AmazonServiceClient client = CreateServiceUrlSnsClient();
        new Utils.SessionReflection().SetClientRegion(client, "ap-southeast-1");
        using var transport = new RecordingHttpClientFactory();
        ((ClientConfig)client.Config).HttpClientFactory = transport;
        var sns = (IAmazonSimpleNotificationService)client;

        EgressBlockedException blocked = await Assert.ThrowsAsync<EgressBlockedException>(
            () => sns.CreateTopicAsync("egress", TestContext.Current.CancellationToken));

        Assert.Equal(0, transport.Requests);
        Assert.Contains(RegionalSnsHost, blocked.Message, StringComparison.Ordinal);
        Assert.Contains("CreateTopic", blocked.Message, StringComparison.Ordinal);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Guard_Should_Let_Loopback_And_Proxied_Requests_Reach_The_Transport(bool proxied)
    {
        // Through a loopback proxy the request names the regional AWS host, but the bytes go to the proxy.
        using AmazonServiceClient client = proxied ? CreateProxiedSnsClient() : CreateServiceUrlSnsClient();
        using var transport = new RecordingHttpClientFactory();
        ((ClientConfig)client.Config).HttpClientFactory = transport;
        var sns = (IAmazonSimpleNotificationService)client;

        NotSupportedException reached = await Assert.ThrowsAsync<NotSupportedException>(() => sns.CreateTopicAsync("egress", TestContext.Current.CancellationToken));
        Assert.Equal(StubHandler.ReachedMessage, reached.Message);

        Assert.Equal(1, transport.Requests);
    }

    private static AmazonServiceClient CreateServiceUrlSnsClient() => CreateSession(useServiceUrl: true).CreateClientByInterface<IAmazonSimpleNotificationService>();

    private static AmazonServiceClient CreateProxiedSnsClient() => CreateSession(useServiceUrl: false).CreateClientByInterface<IAmazonSimpleNotificationService>();

    // Port 9 on loopback: nothing listens there, and the stub transport answers before any connection anyway.
    private static ISession CreateSession(bool useServiceUrl) =>
        SessionStandalone.Init()
                         .WithSessionOptions(new SessionOptions("egress-id", "egress-secret", "egress-token", "eu-central-1"))
                         .WithConfigurationOptions(new ConfigOptions("127.0.0.1", useSsl: false, useLegacyPorts: false, edgePort: 9, useServiceUrl))
                         .Create();

    private sealed class RecordingHttpClientFactory : HttpClientFactory, IDisposable
    {
        private readonly StubHandler _handler = new();

        public int Requests => _handler.Requests;

        public override HttpClient CreateHttpClient(IClientConfig clientConfig) => new(_handler, disposeHandler: false);

        public override bool UseSDKHttpClientCaching(IClientConfig clientConfig) => false;

        public override bool DisposeHttpClientsAfterUse(IClientConfig clientConfig) => true;

        public void Dispose() => _handler.Dispose();
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public const string ReachedMessage = "The request reached the stub transport.";

        private int _requests;

        public int Requests => Volatile.Read(ref _requests);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requests);
            throw new NotSupportedException(ReachedMessage);
        }
    }
}
