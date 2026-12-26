#if !NETFRAMEWORK
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// .NET has a default proxy for every client that names none, such as the one of a company. It must not get what belongs to an
/// emulator on this machine. It stays in charge of an AWS-standard endpoint, which can be a remote host behind it.
/// </summary>
/// <remarks>The default proxy and the variables belong to the process, so the cases run in the collection that never runs in parallel.</remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class DefaultProxyTests : IDisposable
{
    private readonly RegionTestEnvironment _environment = new();
    private readonly IWebProxy _defaultProxy = HttpClient.DefaultProxy;
    private readonly TcpListener _emulator = new(IPAddress.Loopback, 0);
    private readonly TcpListener _proxy = new(IPAddress.Loopback, 0);

    public DefaultProxyTests()
    {
        _emulator.Start();
        _proxy.Start();
        HttpClient.DefaultProxy = new WebProxy(_proxy.LocalEndpoint.ToString());
    }

    public void Dispose()
    {
        HttpClient.DefaultProxy = _defaultProxy;
        _proxy.Dispose();
        _emulator.Dispose();
        _environment.Dispose();
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Default_Proxy_Should_Get_Only_The_Requests_To_An_Aws_Standard_Endpoint_Async(bool isAwsStandard)
    {
        if (isAwsStandard)
        {
            RegionTestEnvironment.Set("AWS_ENDPOINT_URL", $"http://{_emulator.LocalEndpoint}");
        }

        var emulator = (IPEndPoint)_emulator.LocalEndpoint;
        var config = new Config(new ConfigOptions(emulator.Address.ToString(), useSsl: false, emulator.Port, useServiceUrl: true));
        var session = new Session(new SessionOptions("proxy-id", "proxy-secret", "proxy-token", "eu-central-1"), config,
            new ProfileSessionReflection(_environment.EmptyProfile()));
        using var client = session.CreateClientByInterface<IAmazonSimpleNotificationService>(clientConfig =>
        {
            // The SDK's cache would hand the connections of this proxy to a client of another test.
            clientConfig.CacheHttpClient = false;
            // A second attempt would wait for a server that has answered already.
            clientConfig.MaxErrorRetry = 0;
            clientConfig.MaxStaleConnectionRetries = 0;
        });
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var arrivals = Task.WhenAll(RefuseOneAsync(_emulator, stop.Token), RefuseOneAsync(_proxy, stop.Token));

        // Both servers refuse, so the call fails wherever it arrives, and also when it arrives nowhere.
        await Assert.ThrowsAnyAsync<Exception>(() =>
            ((IAmazonSimpleNotificationService)client).CreateTopicAsync("proxy", TestContext.Current.CancellationToken));
        await stop.CancelAsync();

        Assert.Equal([!isAwsStandard, isAwsStandard], await arrivals);
    }

    /// <summary>Refuses one request, and says whether there was one before the test ended.</summary>
    private static async Task<bool> RefuseOneAsync(TcpListener server, CancellationToken cancellationToken)
    {
        try
        {
            using var connection = await server.AcceptTcpClientAsync(cancellationToken);
            var refusal = "HTTP/1.1 403 Forbidden\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray();
            await connection.GetStream().WriteAsync(refusal, cancellationToken);

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}
#endif
