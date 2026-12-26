#if !NETFRAMEWORK
using System.Net;
using SdkWebProxy = Amazon.Runtime.Internal.Util.WebProxy;

#endif
namespace LocalStack.Client.Utils;

internal static class ClientRoute
{
    /// <summary>
    /// ClientConfig's URL and region setters clear one another. Restoring them would lose the
    /// SDK's mixed state for a configured AWS endpoint, so reject a changed route instead.
    /// </summary>
    internal static void Configure(ClientConfig config, Action<ClientConfig> configureClient)
    {
        var url = config.ServiceURL;
        var region = config.RegionEndpoint;
        var signingRegion = config.AuthenticationRegion;
        var signingService = config.AuthenticationServiceName;
        var signingRegions = config.SigV4aSigningRegionSet?.ToArray();
        var fips = config.UseFIPSEndpoint;
        var dualStack = config.UseDualstackEndpoint;
        var disablePrefix = config.DisableHostPrefixInjection;
        var ignoreEndpoints = config.IgnoreConfiguredEndpointUrls;
        var profile = ProfileIdentity(config);
        var serviceId = config.ServiceId;
        var provider = config.EndpointProvider;
        var discovery = config.EndpointDiscoveryEnabled;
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
        var http = config.UseHttp;
        var host = config.ProxyHost;
        var port = config.ProxyPort;
#if NETFRAMEWORK
        var bypass = config.ProxyBypassList?.ToArray();
        var bypassLocal = config.ProxyBypassOnLocal;
#else
        var proxy = config.GetWebProxy();
        // The SDK keeps a mutable proxy object separately from ProxyHost and ProxyPort.
        // Read its own route, never invoke an application's IWebProxy implementation.
        var sdkProxy = proxy as SdkWebProxy;
        var proxyUri = sdkProxy?.ProxyUri?.OriginalString;
        // The proxy of service-URL mode has no address. With one it would send the requests there.
        var address = (proxy as WebProxy)?.Address;
        var factory = config.HttpClientFactory;
        var viaProxy = string.IsNullOrEmpty(config.ServiceURL);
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
        Check(address, (proxy as WebProxy)?.Address, nameof(WebProxy.Address));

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
