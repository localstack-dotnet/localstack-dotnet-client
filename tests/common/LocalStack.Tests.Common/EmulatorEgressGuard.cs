using System;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Threading.Tasks;
using Amazon.Runtime;
using Amazon.Runtime.Internal;
#if NET
using TransportContent = System.Net.Http.HttpContent;
#else
using TransportContent = System.IO.Stream;
#endif

namespace LocalStack.Tests.Common;

/// <summary>
/// Stops every AWS SDK request in this process that would leave the test emulators, right before the SDK's HTTP handler
/// sends it. A request may go to a loopback host or a registered emulator, or through the SDK transport's proxy when that
/// proxy is a registered emulator; anything else throws <see cref="EgressBlockedException" /> before any network I/O.
/// </summary>
/// <remarks>
/// <para>
/// Installed through the SDK's public <see cref="RuntimePipelineCustomizerRegistry" />, which <c>AmazonServiceClient</c> applies
/// to every client it builds, so no fixture or scenario can create an unguarded client. This is test code; the library
/// itself has no such guard. Every test project except the Native AOT ones installs it with its environment, and the probe by itself.
/// </para>
/// <para>
/// The proxy rule reads the proxy the SDK's own transport uses, <see cref="IClientConfig.GetWebProxy" />, not
/// <c>ProxyHost</c>/<c>ProxyPort</c>: those can name a host while the transport has no proxy. A client with a custom
/// <see cref="IClientConfig.HttpClientFactory" /> gets no proxy allowance, because the guard cannot see what that factory
/// does; it may still reach a loopback host or a registered emulator directly. The guard also turns off the transport's
/// automatic redirects, so that a redirect comes back through the pipeline (S3 re-issues its own) instead of being followed
/// below the guard.
/// </para>
/// </remarks>
internal static class EmulatorEgressGuard
{
    private static readonly ConcurrentDictionary<string, byte> Emulators = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Registers the guard for every SDK client this process creates from now on.</summary>
    public static void Install() => RuntimePipelineCustomizerRegistry.Instance.Register(new Customizer());

    /// <summary>Allows requests to an emulator endpoint (host and port), for example a fixture's mapped endpoint.</summary>
    public static void Allow(Uri endpoint)
    {
        Emulators[Key(endpoint.Host, endpoint.Port)] = 0;
    }

    internal static void Check(IRequestContext requestContext)
    {
        IClientConfig config = requestContext.ClientConfig;

        // The SDK reads this when it creates the transport's HttpClient, which happens after this check.
        if (config is ClientConfig { AllowAutoRedirect: true } settable)
        {
            settable.AllowAutoRedirect = false;
        }

        Uri target = requestContext.Request.Endpoint;

        if (IsLoopback(target.Host) || IsEmulator(target.Host, target.Port))
        {
            return;
        }

        // Through the proxy the bytes go to the proxy host, whatever host the request names.
        if (TransportProxy(config, target) is { } proxy && IsEmulator(proxy.Host, proxy.Port))
        {
            return;
        }

        throw new EgressBlockedException(
            $"Egress guard: the {config.ServiceId} client's {requestContext.RequestName} request targets {target.Host}:{target.Port}, " +
            "which is not a test emulator. It was stopped before any network I/O.");
    }

    // The proxy the SDK's own transport sends this request to, or null when it connects directly or a custom factory decides.
    private static Uri? TransportProxy(IClientConfig config, Uri target)
    {
#if NET
        if (config.HttpClientFactory is not null)
        {
            return null;
        }
#endif

        var proxy = config.GetWebProxy();
        return proxy is null || proxy.IsBypassed(target) ? null : proxy.GetProxy(target);
    }

    private static bool IsLoopback(string host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
        (IPAddress.TryParse(host.Trim('[', ']'), out IPAddress? address) && IPAddress.IsLoopback(address));

    private static bool IsEmulator(string host, int port) => Emulators.ContainsKey(Key(host, port));

    private static string Key(string host, int port) => host.Trim('[', ']') + ":" + port.ToString(CultureInfo.InvariantCulture);

    private sealed class Customizer : IRuntimePipelineCustomizer
    {
        public string UniqueName => "LocalStack.Client.Tests.EmulatorEgressGuard";

        // The handler sits directly before the transport, after the endpoint is resolved and the request is signed.
        public void Customize(Type type, RuntimePipeline pipeline) => pipeline.AddHandlerBefore<HttpHandler<TransportContent>>(new GuardHandler());
    }

    private sealed class GuardHandler : PipelineHandler
    {
        public override void InvokeSync(IExecutionContext executionContext)
        {
            Check(executionContext.RequestContext);
            base.InvokeSync(executionContext);
        }

        public override Task<T> InvokeAsync<T>(IExecutionContext executionContext)
        {
            Check(executionContext.RequestContext);
            return base.InvokeAsync<T>(executionContext);
        }
    }
}
