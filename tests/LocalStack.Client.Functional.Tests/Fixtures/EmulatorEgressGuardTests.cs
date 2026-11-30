using System.Net.Http;
using System.Net.Sockets;
using Amazon.Runtime;
using Amazon.Runtime.Endpoints;
using Amazon.Runtime.Internal;
using LocalStack.Client.Options;

namespace LocalStack.Client.Functional.Tests.Fixtures;

/// <summary>
/// Proves the egress guard offline. A request either goes to a stub transport that records it and fails at once, or to a
/// loopback stub server, so no test here opens a connection outside this machine even if the guard were missing.
/// </summary>
public sealed class EmulatorEgressGuardTests
{
    private const string RegionalSnsHost = "sns.ap-southeast-1.amazonaws.com";
    private const string RegisteredEmulator = "http://emulator-a:4566/";
    private const string RedirectHost = "egress-redirect.localhost";

    [Fact]
    public void RegionEndpoint_Assignment_Should_Move_A_Service_Url_Client_To_The_Regional_Aws_Host()
    {
        // Known limit KL-1: a direct assignment clears ServiceURL, so without the guard the request would leave the emulator.
        // Resolved offline; nothing is sent.
        using AmazonServiceClient client = CreateSnsClient(useServiceUrl: true, port: 9);
        ((ClientConfig)client.Config).RegionEndpoint = RegionEndpoint.APSoutheast1;

        Amazon.Runtime.Endpoints.Endpoint endpoint = client.Config.DetermineServiceOperationEndpoint(new ServiceOperationEndpointParameters(new CreateTopicRequest { Name = "egress" }));

        Assert.Null(client.Config.ServiceURL);
        Assert.True(string.IsNullOrEmpty(client.Config.ProxyHost));
        Assert.Equal(RegionalSnsHost, new Uri(endpoint.URL).Host);
    }

    [Fact]
    public async Task Guard_Should_Stop_A_Request_To_A_Non_Emulator_Host_Before_Sending()
    {
        using AmazonServiceClient client = CreateSnsClient(useServiceUrl: true, port: 9);
        ((ClientConfig)client.Config).RegionEndpoint = RegionEndpoint.APSoutheast1;
        using var transport = new RecordingHttpClientFactory();
        ((ClientConfig)client.Config).HttpClientFactory = transport;
        var sns = (IAmazonSimpleNotificationService)client;

        EgressBlockedException blocked = await Assert.ThrowsAsync<EgressBlockedException>(
            () => sns.CreateTopicAsync("egress", TestContext.Current.CancellationToken));

        Assert.Equal(0, transport.Requests);
        Assert.Contains("the SNS client's", blocked.Message, StringComparison.Ordinal);
        Assert.Contains("CreateTopic", blocked.Message, StringComparison.Ordinal);
        Assert.Contains(RegionalSnsHost, blocked.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Guard_Should_Let_A_Loopback_Request_Reach_The_Transport()
    {
        using AmazonServiceClient client = CreateSnsClient(useServiceUrl: true, port: 9);
        using var transport = new RecordingHttpClientFactory();
        ((ClientConfig)client.Config).HttpClientFactory = transport;
        var sns = (IAmazonSimpleNotificationService)client;

        NotSupportedException reached = await Assert.ThrowsAsync<NotSupportedException>(() => sns.CreateTopicAsync("egress", TestContext.Current.CancellationToken));

        Assert.Equal(StubHandler.ReachedMessage, reached.Message);
        Assert.Equal(1, transport.Requests);
    }

    [Fact]
    public async Task Guard_Should_Let_A_Request_Through_A_Registered_Emulator_Proxy_Reach_It()
    {
        // The real SDK transport sends the request for the AWS host to the proxy, here a loopback stub registered as an emulator.
        using var emulator = new LoopbackServer((_, _) => (404, null));
        EmulatorEgressGuard.Allow(emulator.Endpoint);
        using AmazonServiceClient client = CreateSnsClient(useServiceUrl: false, port: emulator.Endpoint.Port);
        var sns = (IAmazonSimpleNotificationService)client;

        Exception failure = await Assert.ThrowsAnyAsync<Exception>(() => sns.CreateTopicAsync("egress", TestContext.Current.CancellationToken));

        Assert.IsNotType<EgressBlockedException>(failure);
        Assert.NotEmpty(emulator.RequestLines);
        Assert.All(emulator.RequestLines, line => Assert.Equal("POST http://sns.eu-central-1.amazonaws.com/ HTTP/1.1", line));
    }

    [Fact]
    public async Task Guard_Should_Not_Let_The_Transport_Follow_A_Redirect_To_A_Rejected_Host()
    {
        // The guard rejects a *.localhost name, which .NET resolves to loopback without DNS, so a followed redirect would show
        // up here as a second request instead of leaving the machine.
        using var stub = new LoopbackServer((path, self) => string.Equals(path, "/redirected", StringComparison.Ordinal)
            ? (200, null)
            : (307, $"http://{RedirectHost}:{self.Port.ToString(CultureInfo.InvariantCulture)}/redirected"));
        Assert.Throws<EgressBlockedException>(() => Decide(new AmazonSimpleNotificationServiceConfig(), new Uri($"http://{RedirectHost}:{stub.Endpoint.Port}/")));
        using AmazonServiceClient client = CreateSnsClient(useServiceUrl: true, port: stub.Endpoint.Port);
        var sns = (IAmazonSimpleNotificationService)client;

        await Assert.ThrowsAnyAsync<Exception>(() => sns.CreateTopicAsync("egress", TestContext.Current.CancellationToken));

        Assert.Equal(["POST / HTTP/1.1"], stub.RequestLines);
    }

    [Fact]
    public void Proxy_Rule_Should_Use_The_Proxy_The_Transport_Uses()
    {
        var target = new Uri("http://" + RegionalSnsHost + "/");
        EmulatorEgressGuard.Allow(new Uri(RegisteredEmulator));

        // A proxy host without a port: the SDK builds no proxy, so the transport would connect to AWS directly.
        Assert.Throws<EgressBlockedException>(() => Decide(new AmazonSimpleNotificationServiceConfig { ProxyHost = "127.0.0.1" }, target));
        Assert.Throws<EgressBlockedException>(() => Decide(new AmazonSimpleNotificationServiceConfig { ProxyHost = "emulator-a" }, target));
        // A loopback proxy that is not a registered emulator could forward anywhere.
        Assert.Throws<EgressBlockedException>(() => Decide(new AmazonSimpleNotificationServiceConfig { ProxyHost = "127.0.0.1", ProxyPort = 9 }, target));
        // A custom factory builds its own transport, so the guard cannot see its proxy.
        using var factory = new RecordingHttpClientFactory();
        Assert.Throws<EgressBlockedException>(() => Decide(new AmazonSimpleNotificationServiceConfig { ProxyHost = "emulator-a", ProxyPort = 4566, HttpClientFactory = factory }, target));

        Decide(new AmazonSimpleNotificationServiceConfig { ProxyHost = "emulator-a", ProxyPort = 4566 }, target);
    }

    [Fact]
    public void Registered_Emulator_Should_Be_Allowed_Only_At_Its_Host_And_Port()
    {
        EmulatorEgressGuard.Allow(new Uri(RegisteredEmulator));
        var config = new AmazonSimpleNotificationServiceConfig();

        Decide(config, new Uri(RegisteredEmulator));
        Decide(config, new Uri("http://EMULATOR-A:4566/"));
        Assert.Throws<EgressBlockedException>(() => Decide(config, new Uri("http://emulator-a:4575/")));
        Assert.Throws<EgressBlockedException>(() => Decide(config, new Uri("http://sub.emulator-a:4566/")));
        Assert.Throws<EgressBlockedException>(() => Decide(config, new Uri("http://emulator-a.example:4566/")));
    }

    // Runs the guard's decision for one request without sending anything; it throws when the guard would block.
    internal static void Decide(IClientConfig config, Uri target)
    {
        var request = new DefaultRequest(new CreateTopicRequest(), "SNS") { Endpoint = target };
        var context = new RequestContext(enableMetric: false) { ClientConfig = config, Request = request, OriginalRequest = request.OriginalRequest };
        EmulatorEgressGuard.Check(context);
    }

    private static AmazonServiceClient CreateSnsClient(bool useServiceUrl, int port) =>
        SessionStandalone.Init()
                         .WithSessionOptions(new SessionOptions("egress-id", "egress-secret", "egress-token", "eu-central-1"))
                         .WithConfigurationOptions(new ConfigOptions("127.0.0.1", useSsl: false, useLegacyPorts: false, edgePort: port, useServiceUrl))
                         .Create()
                         .CreateClientByInterface<IAmazonSimpleNotificationService>();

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

    /// <summary>Answers each HTTP request on loopback with the status and <c>Location</c> its path (and the server's own endpoint) map to, and records the request line.</summary>
    private sealed class LoopbackServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly Func<string, Uri, (int Status, string? Location)> _respond;
        private readonly List<string> _requestLines = [];
        private readonly CancellationTokenSource _stop = new();

        public LoopbackServer(Func<string, Uri, (int Status, string? Location)> respond)
        {
            _respond = respond;
            _listener.Start();
            // The loop ends by itself once the listener stops, and it catches what stopping throws.
            _ = Task.Run(AcceptAsync, _stop.Token);
        }

        public Uri Endpoint => new UriBuilder(Uri.UriSchemeHttp, "127.0.0.1", ((IPEndPoint)_listener.LocalEndpoint).Port).Uri;

        public IReadOnlyList<string> RequestLines
        {
            get
            {
                lock (_requestLines)
                {
                    return [.. _requestLines];
                }
            }
        }

        public void Dispose()
        {
            _stop.Cancel();
            _listener.Dispose();
            _stop.Dispose();
        }

        private async Task AcceptAsync()
        {
            while (!_stop.IsCancellationRequested)
            {
                TcpClient connection;
                try
                {
                    connection = await _listener.AcceptTcpClientAsync(_stop.Token).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is SocketException or ObjectDisposedException or OperationCanceledException)
                {
                    return;
                }

                using (connection)
                {
                    await AnswerAsync(connection.GetStream()).ConfigureAwait(false);
                }
            }
        }

        private async Task AnswerAsync(NetworkStream stream)
        {
            var buffer = new byte[8192];
            try
            {
                // Read until the request line is complete; TCP may deliver it in more than one segment.
                int read = 0;
                int end;
                while ((end = Encoding.ASCII.GetString(buffer, 0, read).IndexOf("\r\n", StringComparison.Ordinal)) < 0 && read < buffer.Length)
                {
                    int received = await stream.ReadAsync(buffer.AsMemory(read), _stop.Token).ConfigureAwait(false);
                    if (received == 0)
                    {
                        break;
                    }

                    read += received;
                }

                string requestLine = end < 0 ? Encoding.ASCII.GetString(buffer, 0, read) : Encoding.ASCII.GetString(buffer, 0, end);
                lock (_requestLines)
                {
                    _requestLines.Add(requestLine);
                }

                string[] parts = requestLine.Split(' ');
                string path = parts.Length > 1 && Uri.TryCreate(parts[1], UriKind.Absolute, out Uri? absolute) ? absolute.AbsolutePath : parts.ElementAtOrDefault(1) ?? "/";
                (int status, string? location) = _respond(path, Endpoint);
                string response = $"HTTP/1.1 {status.ToString(CultureInfo.InvariantCulture)} Stub\r\n" + (location is null ? string.Empty : $"Location: {location}\r\n") +
                                  "Content-Length: 0\r\nConnection: close\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(response).AsMemory(), _stop.Token).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is IOException or OperationCanceledException)
            {
                // The client may close first; a request line read before that is already recorded.
                return;
            }
        }
    }
}
