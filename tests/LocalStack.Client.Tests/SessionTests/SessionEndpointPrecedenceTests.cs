using System.IO;
using LocalStack.Client.Contracts;

namespace LocalStack.Client.Tests.SessionTests;

/// <summary>
/// Pins the endpoint precedence and signing region contract on the injected-helper creation paths.
/// </summary>
/// <remarks>
/// Each case reads a temporary shared-config file through the client configuration's <see cref="Profile" />, so no
/// environment variable is changed. The SDK reads the FIPS and dual-stack flags from the process environment and
/// the default profile only, not from <see cref="ClientConfig.Profile" />, so the flag cases set them on the
/// configuration the helper returns; the functional P11 cases exercise the environment variables.
/// </remarks>
public sealed class SessionEndpointPrecedenceTests : IDisposable
{
    private const string Region = "eu-central-1";
    private const string ProfileEndpoint = "http://b-host:4566/";
    private const string ProfileEndpointLine = "endpoint_url = http://b-host:4566";

    // A Type value, not a literal, so the call exercises the Type overload the generic one would bypass.
    private static readonly Type MockServiceInterface = typeof(IMockAmazonService);

    private readonly string _profileDirectory = Path.Combine(Path.GetTempPath(), "localstack-endpoint-precedence-" + Guid.NewGuid().ToString("N"));
    private readonly MockAwsServiceEndpoint _endpoint = new();

    public SessionEndpointPrecedenceTests()
    {
        Directory.CreateDirectory(_profileDirectory);
    }

    public void Dispose()
    {
        Directory.Delete(_profileDirectory, recursive: true);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Default_Mode_Without_Aws_Endpoint_Should_Keep_Proxy_And_RegionEndpoint(bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface);

        AssertDefaultMode(client.Config);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void UseServiceUrl_Should_Use_ServiceUrl_Sign_RegionName_And_Skip_Proxy(bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, useServiceUrl: true);
        IClientConfig config = client.Config;

        Assert.Equal(_endpoint.ServiceUrl.AbsoluteUri, config.ServiceURL);
        Assert.Equal(Region, config.AuthenticationRegion);
        Assert.True(string.IsNullOrEmpty(config.ProxyHost));
        Assert.Null(config.RegionEndpoint);
        Assert.True(config.DisableHostPrefixInjection);
        Assert.False(config.UseFIPSEndpoint);
        Assert.False(config.UseDualstackEndpoint);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Profile_Endpoint_Url_Should_Win_Over_The_Client_Endpoint(bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, ProfileEndpointLine);
        IClientConfig config = client.Config;

        Assert.Equal(ProfileEndpoint, config.ServiceURL);
        Assert.Equal(Region, config.RegionEndpoint.SystemName);
        Assert.Equal(Region, config.AuthenticationRegion);
        Assert.True(string.IsNullOrEmpty(config.ProxyHost));
        Assert.True(config.DisableHostPrefixInjection);
        Assert.False(config.UseFIPSEndpoint);
        Assert.False(config.UseDualstackEndpoint);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Profile_Endpoint_Url_Should_Win_Over_UseServiceUrl(bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, ProfileEndpointLine, useServiceUrl: true);

        Assert.NotEqual(_endpoint.ServiceUrl.AbsoluteUri, client.Config.ServiceURL, StringComparer.Ordinal);
        Assert.Equal(ProfileEndpoint, client.Config.ServiceURL);
        Assert.Equal(Region, client.Config.RegionEndpoint?.SystemName);
        Assert.Equal(Region, client.Config.AuthenticationRegion);
        Assert.True(string.IsNullOrEmpty(client.Config.ProxyHost));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Ignore_Configured_Endpoint_Urls_Should_Keep_The_Client_Endpoint(bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, ProfileEndpointLine + "\nignore_configured_endpoint_urls = true");

        AssertDefaultMode(client.Config);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Explicit_Endpoint_Should_Force_Fips_And_DualStack_Off(bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, ProfileEndpointLine, configure: EnableFipsAndDualStack);

        Assert.False(client.Config.UseFIPSEndpoint);
        Assert.False(client.Config.UseDualstackEndpoint);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Default_Mode_Should_Leave_Fips_And_DualStack_Unchanged(bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, configure: EnableFipsAndDualStack);
        IClientConfig config = client.Config;

        Assert.True(config.UseFIPSEndpoint);
        Assert.True(config.UseDualstackEndpoint);
        Assert.Equal(_endpoint.Host, config.ProxyHost);
        Assert.Equal(_endpoint.Port, config.ProxyPort);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Explicit_Endpoint_Should_Keep_Session_Credentials(bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface,
            ProfileEndpointLine + "\naws_access_key_id = profile-id\naws_secret_access_key = profile-secret");

        ImmutableCredentials credentials = client.AwsCredentials.GetCredentials();
        Assert.Equal("fixture-id", credentials.AccessKey);
        Assert.Equal("fixture-secret", credentials.SecretKey);
        Assert.Equal("fixture-token", credentials.Token);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Preset_ServiceUrl_From_Injected_Reflection_Should_Not_Count_As_An_Aws_Standard_Endpoint(bool byInterface)
    {
        // The profile carries no endpoint, so only the injected helper's preset can supply one.
        using MockAmazonServiceClient client = CreateClient(byInterface, configure: config => config.ServiceURL = "http://preset:1/");

        AssertDefaultMode(client.Config);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Blank_RegionName_With_Explicit_Endpoint_Should_Leave_Signing_Region_Unset(bool byInterface, bool profileEndpoint)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, profileEndpoint ? ProfileEndpointLine : string.Empty, useServiceUrl: true, regionName: string.Empty);

        Assert.Null(client.Config.AuthenticationRegion);
        Assert.Null(client.Config.RegionEndpoint);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Blank_RegionName_Should_Keep_The_Profile_Endpoint_When_RegionEndpoint_Is_Read(bool byInterface)
    {
        // The profile region would be the SDK's default region; reading RegionEndpoint must not probe it and drop the endpoint.
        using MockAmazonServiceClient client = CreateClient(byInterface, "region = us-west-2\n" + ProfileEndpointLine, useServiceUrl: true, regionName: string.Empty);

        Assert.Equal(ProfileEndpoint, client.Config.ServiceURL);
        Assert.Null(client.Config.RegionEndpoint);
        Assert.Equal(ProfileEndpoint, client.Config.ServiceURL);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Empty_Service_Specific_Profile_Endpoint_Should_Fall_Back_To_The_Proxy(bool byInterface)
    {
        // The SDK resolves an empty endpoint value to an empty ServiceURL, which its endpoint rules reject.
        using MockAmazonServiceClient client = CreateClient(byInterface, "services = svc\n[services svc]\nmock_amazon_service =\n  endpoint_url =");

        AssertDefaultMode(client.Config);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Fips_Pseudo_Region_Should_Sign_Explicit_Endpoints_With_The_Normalized_Region(bool byInterface)
    {
        // The SDK maps a fips- pseudo region to its base region when RegionEndpoint is set, so both modes sign for us-west-2.
        using MockAmazonServiceClient explicitClient = CreateClient(byInterface, useServiceUrl: true, regionName: "fips-us-west-2");
        using MockAmazonServiceClient proxyClient = CreateClient(byInterface, regionName: "fips-us-west-2");

        Assert.Equal("us-west-2", explicitClient.Config.AuthenticationRegion);
        Assert.False(explicitClient.Config.UseFIPSEndpoint);
        Assert.Equal("us-west-2", proxyClient.Config.RegionEndpoint.SystemName);
    }

    [Theory]
    [InlineData("my-region", false)]
    [InlineData("my-region", true)]
    [InlineData("UPPER", false)]
    [InlineData("UPPER", true)]
    public void UseServiceUrl_Should_Accept_An_Unknown_But_Valid_RegionName(string regionName, bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, useServiceUrl: true, regionName: regionName);

        Assert.Equal(regionName, client.Config.AuthenticationRegion);
    }

    [Theory]
    [InlineData("bad_region", false)]
    [InlineData("bad_region", true)]
    [InlineData("not a label", false)]
    [InlineData("-lead", true)]
    [InlineData("a..b", false)]
    [InlineData("x/y", true)]
    public void UseServiceUrl_Should_Reject_A_RegionName_That_Is_Not_A_Host_Label(string regionName, bool byInterface)
    {
        // The region must be valid in every mode now, because it is the signing region of the explicit endpoint.
        var exception = Assert.Throws<AmazonClientException>(() => CreateClient(byInterface, useServiceUrl: true, regionName: regionName));

        Assert.Contains($"'{regionName}'", exception.Message, StringComparison.Ordinal);
    }

    private static void EnableFipsAndDualStack(ClientConfig config)
    {
        config.UseFIPSEndpoint = true;
        config.UseDualstackEndpoint = true;
    }

    private void AssertDefaultMode(IClientConfig config)
    {
        Assert.Null(config.ServiceURL);
        Assert.Equal(_endpoint.Host, config.ProxyHost);
        Assert.Equal(_endpoint.Port, config.ProxyPort);
        Assert.Equal(Region, config.RegionEndpoint.SystemName);
        Assert.Null(config.AuthenticationRegion);
    }

    private MockAmazonServiceClient CreateClient(bool byInterface, string profileBody = "", bool useServiceUrl = false, string regionName = Region,
                                                 Action<ClientConfig>? configure = null)
    {
        var reflection = new ProfileReflection(WriteProfile(profileBody), configure);
        var config = new Mock<IConfig>(MockBehavior.Strict);
        config.Setup(c => c.GetAwsServiceEndpoint(MockServiceMetadata.MockServiceId)).Returns(_endpoint);
        config.Setup(c => c.GetConfigOptions()).Returns(new ConfigOptions());
        var session = new Session(new SessionOptions("fixture-id", "fixture-secret", "fixture-token", regionName), config.Object, reflection);

        AmazonServiceClient client = byInterface
            ? session.CreateClientByInterface(MockServiceInterface, useServiceUrl)
            : session.CreateClientByImplementation<MockAmazonServiceClient>(useServiceUrl);

        return Assert.IsType<MockAmazonServiceClient>(client);
    }

    private Profile WriteProfile(string body)
    {
        // The SDK treats the profile location as a credentials file and reads profile settings from the sibling config file.
        string credentials = Path.Combine(_profileDirectory, "credentials");
        File.WriteAllText(credentials, string.Empty);
        File.WriteAllText(Path.Combine(_profileDirectory, "config"), "[profile p3]\n" + body + "\n");

        return new Profile("p3", credentials);
    }

    /// <summary>Returns the mock configuration with a profile, as an application's customized helper could.</summary>
    private sealed class ProfileReflection : ISessionReflection
    {
        private readonly SessionReflection _inner = new();
        private readonly Profile _profile;
        private readonly Action<ClientConfig>? _configure;

        public ProfileReflection(Profile profile, Action<ClientConfig>? configure)
        {
            _profile = profile;
            _configure = configure;
        }

        // The mock client has no SDK service metadata field for the default helper to read.
        public IServiceMetadata ExtractServiceMetadata<TClient>() where TClient : AmazonServiceClient => new MockServiceMetadata();

        public IServiceMetadata ExtractServiceMetadata(Type clientType) => new MockServiceMetadata();

        public ClientConfig CreateClientConfig<TClient>() where TClient : AmazonServiceClient => CreateClientConfig(typeof(TClient));

        public ClientConfig CreateClientConfig(Type clientType)
        {
            MockClientConfig config = MockClientConfig.CreateDefaultMockClientConfig();
            config.Profile = _profile;
            _configure?.Invoke(config);

            return config;
        }

        public bool SetForcePathStyle(ClientConfig clientConfig, bool value = true) => _inner.SetForcePathStyle(clientConfig, value);

        public void SetClientRegion(AmazonServiceClient amazonServiceClient, string systemName) => _inner.SetClientRegion(amazonServiceClient, systemName);
    }
}
