#if !NETFRAMEWORK
using SdkWebProxy = Amazon.Runtime.Internal.Util.WebProxy;

#endif
namespace LocalStack.Client.Utils;

internal static class ClientRoute
{
    // ClientConfig's URL and region setters clear one another. Restoring them would lose the
    // SDK's mixed state for a configured AWS endpoint, so reject a changed route instead.
    internal static void Configure(ClientConfig config, Action<ClientConfig> configureClient)
    {
        string? url = config.ServiceURL;
        RegionEndpoint? region = config.RegionEndpoint;
        string? signingRegion = config.AuthenticationRegion;
        string? signingService = config.AuthenticationServiceName;
        string[]? signingRegions = config.SigV4aSigningRegionSet?.ToArray();
        bool fips = config.UseFIPSEndpoint;
        bool dualStack = config.UseDualstackEndpoint;
        bool disablePrefix = config.DisableHostPrefixInjection;
        bool ignoreEndpoints = config.IgnoreConfiguredEndpointUrls;
        var profile = ProfileIdentity(config);
        string? serviceId = config.ServiceId;
        var provider = config.EndpointProvider;
        bool discovery = config.EndpointDiscoveryEnabled;
        var accountMode = config.AccountIdEndpointMode;

        ConfigureWithTransportGuard(config, configureClient);

        Check(url, config.ServiceURL, nameof(config.ServiceURL));
        Check(region, config.RegionEndpoint, nameof(config.RegionEndpoint));
        Check(signingRegion, config.AuthenticationRegion, nameof(config.AuthenticationRegion));
        Check(signingService, config.AuthenticationServiceName, nameof(config.AuthenticationServiceName));
        CheckList(signingRegions, config.SigV4aSigningRegionSet, nameof(config.SigV4aSigningRegionSet));
        Check(fips, config.UseFIPSEndpoint, nameof(config.UseFIPSEndpoint));
        Check(dualStack, config.UseDualstackEndpoint, nameof(config.UseDualstackEndpoint));
        Check(disablePrefix, config.DisableHostPrefixInjection, nameof(config.DisableHostPrefixInjection));
        Check(ignoreEndpoints, config.IgnoreConfiguredEndpointUrls, nameof(config.IgnoreConfiguredEndpointUrls));
        Check(profile, ProfileIdentity(config), nameof(config.Profile));
        Check(serviceId, config.ServiceId, nameof(config.ServiceId));
        Check(true, ReferenceEquals(provider, config.EndpointProvider), nameof(config.EndpointProvider));
        Check(discovery, config.EndpointDiscoveryEnabled, nameof(config.EndpointDiscoveryEnabled));
        Check(accountMode, config.AccountIdEndpointMode, nameof(config.AccountIdEndpointMode));
    }

    private static (string? Name, string? Location)? ProfileIdentity(ClientConfig config) =>
        config.Profile is { } profile ? (profile.Name, profile.Location) : null;

    private static void ConfigureWithTransportGuard(ClientConfig config, Action<ClientConfig> configureClient)
    {
        bool http = config.UseHttp;
        string? host = config.ProxyHost;
        int port = config.ProxyPort;
#if NETFRAMEWORK
        string[]? bypass = config.ProxyBypassList?.ToArray();
        bool bypassLocal = config.ProxyBypassOnLocal;
#else
        var proxy = config.GetWebProxy();
        // The SDK keeps a mutable proxy object separately from ProxyHost and ProxyPort.
        // Read its own route, never invoke an application's IWebProxy implementation.
        var sdkProxy = proxy as SdkWebProxy;
        string? proxyUri = sdkProxy?.ProxyUri?.OriginalString;
        var factory = config.HttpClientFactory;
        bool viaProxy = string.IsNullOrEmpty(config.ServiceURL);
#endif

        configureClient(config);

        Check(http, config.UseHttp, nameof(config.UseHttp));
        Check(host, config.ProxyHost, nameof(config.ProxyHost));
        Check(port, config.ProxyPort, nameof(config.ProxyPort));
#if NETFRAMEWORK
        CheckList(bypass, config.ProxyBypassList, nameof(config.ProxyBypassList));
        Check(bypassLocal, config.ProxyBypassOnLocal, nameof(config.ProxyBypassOnLocal));
#else
        Check(true, ReferenceEquals(proxy, config.GetWebProxy()), nameof(config.SetWebProxy));
        Check(proxyUri, sdkProxy?.ProxyUri?.OriginalString, nameof(SdkWebProxy.ProxyUri));

        if (viaProxy)
        {
            Check(true, ReferenceEquals(factory, config.HttpClientFactory), nameof(config.HttpClientFactory));
        }
#endif
    }

    private static void CheckList(string[]? before, List<string>? after, string field) =>
        Check(true, before is null ? after is null : after is not null && before.SequenceEqual(after, StringComparer.Ordinal), field);

    private static void Check<T>(T before, T after, string field)
    {
        if (!EqualityComparer<T>.Default.Equals(before, after))
        {
            throw new MisconfiguredClientException($"The client configuration callback cannot change {field} in LocalStack mode.");
        }
    }
}
