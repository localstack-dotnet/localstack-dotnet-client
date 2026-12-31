using System.Net;
using Amazon.Runtime.Endpoints;
using LocalStack.Client.Contracts;

namespace LocalStack.Client.Tests.SessionTests;

public sealed partial class SessionEndpointPrecedenceTests
{
    private static readonly Type MockServiceImplementation = typeof(MockAmazonServiceClient);

    [Theory]
    [MemberData(nameof(PathsAndModes))]
    public void Callback_Should_Preserve_Automatic_Region_Rejection(bool byInterface, bool serviceUrlSetting)
    {
        var session = CreateSession("", serviceUrlSetting, Region, null);
        void CheckRoute(ClientConfig config) => AssertServiceUrlMode(config);
        using var client = byInterface
            ? session.CreateClientByInterface(RegionRejectingInterface, CheckRoute)
            : session.CreateClientByImplementation<MockRegionRejectingServiceClient>(CheckRoute);
        AssertServiceUrlMode(client.Config);
    }

    [Theory]
    [MemberData(nameof(PathsAndModes))]
    public void Callback_Should_Keep_Empty_Profile_Endpoint_Fallback_And_Normalized_Signing_Region(bool byInterface, bool serviceUrlSetting)
    {
        const string empty = "services = svc\n[services svc]\nmock_amazon_service =\n  endpoint_url =";
        var session = CreateSession(empty, serviceUrlSetting, "fips-us-west-2", null);
        using var client = CreateConfigured(session, byInterface, false, config => config.MaxErrorRetry = 2);
        Assert.Equal(2, client.Config.MaxErrorRetry);
        Assert.Equal("us-west-2", serviceUrlSetting ? client.Config.AuthenticationRegion : client.Config.RegionEndpoint.SystemName);
        Assert.Equal(serviceUrlSetting ? _endpoint.ServiceUrl.AbsoluteUri : null, client.Config.ServiceURL);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Callback_Should_Keep_The_Profile_Endpoint_With_A_Blank_Region(bool byInterface)
    {
        var session = CreateSession(ProfileEndpointLine, true, "", null);
        using var client = CreateConfigured(session, byInterface, false, config => Assert.Null(config.RegionEndpoint));
        Assert.Equal(ProfileEndpoint, client.Config.ServiceURL);
        Assert.Null(client.Config.AuthenticationRegion);
    }

    [Theory]
    [MemberData(nameof(PathsAndModes))]
    public void Callback_Should_See_The_Resolved_Config_Once_On_All_Four_Paths(bool byInterface, bool serviceUrlSetting)
    {
        foreach (var generic in new[] { false, true })
        {
            var session = Assert.IsAssignableFrom<IConfigurableSession>(CreateSession("", serviceUrlSetting, Region, null));
            ClientConfig? actual = null;
            void Configure(ClientConfig config)
            {
                Assert.Null(actual);
                actual = config;
                Assert.Equal(serviceUrlSetting ? _endpoint.ServiceUrl.AbsoluteUri : null, config.ServiceURL);
                config.Timeout = TimeSpan.FromSeconds(17);
                config.MaxErrorRetry = 7;
            }

            using var client = CreateConfigured(session, byInterface, generic, Configure);
            Assert.Same(actual, client.Config);
            Assert.Equal(TimeSpan.FromSeconds(17), client.Config.Timeout);
            Assert.Equal(7, client.Config.MaxErrorRetry);
            var failure = new InvalidOperationException();
            Assert.Same(failure, Assert.Throws<InvalidOperationException>(() =>
                CreateConfigured(session, byInterface, generic, _ => throw failure)));
            Assert.Throws<ArgumentNullException>("configureClient", () => CreateConfigured(session, byInterface, generic, null!));
        }
    }

    private static AmazonServiceClient CreateConfigured(IConfigurableSession session, bool byInterface, bool generic, Action<ClientConfig> callback) =>
        (byInterface, generic) switch
        {
            (true, true) => session.CreateClientByInterface<IMockAmazonService>(callback),
            (true, false) => session.CreateClientByInterface(MockServiceInterface, callback),
            (false, true) => session.CreateClientByImplementation<MockAmazonServiceClient>(callback),
            (false, false) => session.CreateClientByImplementation(MockServiceImplementation, callback),
        };

    [Theory]
    [MemberData(nameof(PathsAndModes))]
    public void Profile_Endpoint_Should_Survive_Reads_But_Not_A_Setter_That_Clears_The_Region(bool byInterface, bool serviceUrlSetting)
    {
        var session = CreateSession(ProfileEndpointLine, serviceUrlSetting, Region, null);
        using var client = CreateConfigured(session, byInterface, false, config =>
        {
            Assert.Equal(ProfileEndpoint, config.ServiceURL);
            Assert.Equal(Region, config.RegionEndpoint.SystemName);
        });
        Assert.Equal(ProfileEndpoint, client.Config.ServiceURL);
        Assert.Equal(Region, client.Config.AuthenticationRegion);
        var error = Assert.Throws<MisconfiguredClientException>(() =>
            CreateConfigured(session, byInterface, false, config =>
            {
                var url = config.ServiceURL;
                config.ServiceURL = url;
            }));
        Assert.Contains(nameof(ClientConfig.RegionEndpoint), error.Message, StringComparison.Ordinal);
    }

    private static readonly Dictionary<string, Action<ClientConfig>> Forbidden = new(StringComparer.Ordinal)
    {
        [nameof(ClientConfig.ServiceURL)] = c => c.ServiceURL = "http://other.invalid/",
        [nameof(ClientConfig.RegionEndpoint)] = c => c.RegionEndpoint = RegionEndpoint.USWest1,
        [nameof(ClientConfig.AuthenticationRegion)] = c => c.AuthenticationRegion = "other-region",
        [nameof(ClientConfig.AuthenticationServiceName)] = c => c.AuthenticationServiceName = "other-service",
        [nameof(ClientConfig.SigV4aSigningRegionSet)] = c => c.SigV4aSigningRegionSet.Add("other-region"),
        [nameof(ClientConfig.UseFIPSEndpoint)] = c => c.UseFIPSEndpoint = !c.UseFIPSEndpoint,
        [nameof(ClientConfig.UseDualstackEndpoint)] = c => c.UseDualstackEndpoint = !c.UseDualstackEndpoint,
        [nameof(ClientConfig.DisableHostPrefixInjection)] = c => c.DisableHostPrefixInjection = !c.DisableHostPrefixInjection,
        [nameof(ClientConfig.IgnoreConfiguredEndpointUrls)] = c => c.IgnoreConfiguredEndpointUrls = !c.IgnoreConfiguredEndpointUrls,
        [nameof(ClientConfig.Profile)] = c => c.Profile.Name = "other-profile",
        [nameof(ClientConfig.ServiceId)] = c => c.ServiceId = "other-id",
        [nameof(ClientConfig.EndpointProvider)] = c => c.EndpointProvider = Mock.Of<IEndpointProvider>(),
        [nameof(ClientConfig.EndpointDiscoveryEnabled)] = c => c.EndpointDiscoveryEnabled = !c.EndpointDiscoveryEnabled,
        [nameof(ClientConfig.AccountIdEndpointMode)] = c => c.AccountIdEndpointMode = AccountIdEndpointMode.REQUIRED,
        [nameof(ClientConfig.UseHttp)] = c => c.UseHttp = !c.UseHttp,
        [nameof(ClientConfig.ProxyHost)] = c => c.ProxyHost = "other.invalid",
        [nameof(ClientConfig.ProxyPort)] = c => c.ProxyPort++,
#if NETFRAMEWORK
        [nameof(ClientConfig.ProxyBypassList)] = c => c.ProxyBypassList = ["example"],
        [nameof(ClientConfig.ProxyBypassOnLocal)] = c => c.ProxyBypassOnLocal = !c.ProxyBypassOnLocal,
        [nameof(ClientConfig.SetWebProxy)] = c => c.SetWebProxy(new WebProxy("other.invalid", 1234)),
#else
        [nameof(ClientConfig.SetWebProxy)] = c => c.SetWebProxy(Mock.Of<IWebProxy>()),
        [nameof(ClientConfig.HttpClientFactory)] = c => c.HttpClientFactory = Mock.Of<HttpClientFactory>(),
#endif
    };

    public static TheoryData<string> RoutingFields => [.. Forbidden.Keys];

    [Fact]
    public void Every_ClientConfig_Setter_Should_Have_A_Routing_Decision()
    {
        // User-owned members by purpose. The forbidden list doubles as the per-member mutation suite.
        string[] userOwned =
        [
            // Timeouts, connection management and retries do not choose a destination.
            "Timeout", "MaxErrorRetry", "RetryMode", "ThrottleRetries", "FastFailRequests", "ResignRetries",
            "MaxStaleConnectionRetries", "DisableClockSkewCorrection", "AllowAutoRedirect", "SetUseNagleIfAvailable",
#if NETFRAMEWORK
            "ConnectionLimit", "MaxIdleTime", "ReadWriteTimeout", "UseNagleAlgorithm",
#else
            "ConnectTimeout", "CacheHttpClient", "HttpClientCacheSize", "MaxConnectionsPerServer",
#endif
            // Diagnostics and payload handling.
            "LogMetrics", "LogResponse", "DisableLogging", "TelemetryProvider", "ClientAppId", "UseAlternateUserAgentHeader",
            "BufferSize", "ProgressUpdateInterval", "JsonMaxDepth", "DisableRequestCompression", "RequestMinCompressionSizeBytes",
            "RequestChecksumCalculation", "ResponseChecksumValidation",
            // Authentication mechanism, defaults and caching; the session supplies credentials and signing scope.
            "SignatureMethod", "AuthSchemePreference", "DefaultConfigurationMode", "ProxyCredentials", "DefaultAWSCredentials",
            "IdentityResolverConfiguration", "AWSTokenProvider", "EndpointDiscoveryCacheLimit",
        ];
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;
        var properties = typeof(ClientConfig).GetProperties(flags).Where(p => p.SetMethod is { IsPublic: true }).Select(p => p.Name);
        var methods = typeof(ClientConfig).GetMethods(flags).Where(m => m.Name.StartsWith("Set", StringComparison.Ordinal)).Select(m => m.Name);
        Assert.Equal(userOwned.Concat(Forbidden.Keys).OrderBy(x => x, StringComparer.Ordinal),
            properties.Concat(methods).OrderBy(x => x, StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(RoutingFields))]
    public void Routing_Changes_Should_Fail_Before_Construction(string field)
    {
        var session = CreateSession("", false, Region, c => c.SigV4aSigningRegionSet = [Region]);
        var error = Assert.Throws<MisconfiguredClientException>(() => session.CreateClientByInterface<IMockAmazonService>(Forbidden[field]));

#if NETFRAMEWORK
        if (string.Equals(field, nameof(ClientConfig.SetWebProxy), StringComparison.Ordinal))
        {
            field = nameof(ClientConfig.ProxyHost);
        }
#endif
        Assert.Contains(field, error.Message, StringComparison.Ordinal);
    }

#if !NETFRAMEWORK
    [Theory]
    [InlineData("port")]
    [InlineData("host")]
    [InlineData("scheme")]
    [InlineData("clear")]
    public void In_Place_Proxy_Uri_Changes_Should_Fail_Before_Construction(string change)
    {
        var session = CreateSession("", false, Region, null);
        var error = Assert.Throws<MisconfiguredClientException>(() => session.CreateClientByInterface<IMockAmazonService>(config =>
        {
            var proxy = Assert.IsType<Amazon.Runtime.Internal.Util.WebProxy>(config.GetWebProxy());
            var original = proxy.ProxyUri;
            proxy.ProxyUri = change switch
            {
                "port" => new UriBuilder(original) { Port = original.Port + 1 }.Uri,
                "host" => new UriBuilder(original) { Host = "other.invalid" }.Uri,
                "scheme" => new UriBuilder(original) { Scheme = Uri.UriSchemeHttps }.Uri,
                "clear" => null,
                _ => throw new InvalidOperationException("Unknown proxy mutation."),
            };
            Assert.Same(proxy, config.GetWebProxy());
            Assert.Equal(original.Host, config.ProxyHost);
            Assert.Equal(original.Port, config.ProxyPort);
        }));
        Assert.Contains("ProxyUri", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("other.invalid", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void In_Place_Proxy_Address_In_Service_Url_Mode_Should_Fail_Before_Construction()
    {
        var session = CreateSession("", true, Region, null);
        var error = Assert.Throws<MisconfiguredClientException>(() => session.CreateClientByInterface<IMockAmazonService>(config =>
            Assert.IsType<WebProxy>(config.GetWebProxy()).Address = new Uri("http://other.invalid/")));
        Assert.Contains("Address", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(PathsAndModes))]
    public void Explicit_Endpoint_Should_Allow_A_Custom_Http_Factory(bool byInterface, bool serviceUrlSetting)
    {
        var session = CreateSession(serviceUrlSetting ? "" : ProfileEndpointLine, serviceUrlSetting, Region, null);
        var factory = Mock.Of<HttpClientFactory>();
        using var client = CreateConfigured(session, byInterface, false, c => c.HttpClientFactory = factory);
        Assert.Same(factory, ((ClientConfig)client.Config).HttpClientFactory);
    }
#endif
}
