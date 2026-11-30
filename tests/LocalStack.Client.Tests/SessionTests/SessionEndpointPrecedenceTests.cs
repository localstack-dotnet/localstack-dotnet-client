using System.ComponentModel;
using System.IO;
using LocalStack.Client.Contracts;

namespace LocalStack.Client.Tests.SessionTests;

/// <summary>
/// Pins the endpoint precedence and signing region contract on the injected-helper creation paths, with the
/// <c>LocalStack:Config:UseServiceUrl</c> setting off and on.
/// </summary>
/// <remarks>
/// Each case reads a temporary shared-config file through the client configuration's <see cref="Profile" />. The class
/// clears the variables that could override that file or move an endpoint or region, through <see cref="AwsEnvironmentScope" />,
/// so it runs in a collection that never runs in parallel. The SDK reads the FIPS and dual-stack flags from the process environment and
/// the default profile only, not from <see cref="ClientConfig.Profile" />, so the flag cases set them on the
/// configuration the helper returns; the functional P11 cases exercise the environment variables. A row whose result
/// does not depend on the setting runs in both modes; a row whose result does is a pair of tests, one per mode.
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class SessionEndpointPrecedenceTests : IDisposable
{
    private const string Region = "eu-central-1";
    private const string ProfileEndpoint = "http://b-host:4566/";
    private const string ProfileEndpointLine = "endpoint_url = http://b-host:4566";

    // Type values, not literals, so the calls exercise the Type overload the generic one would bypass.
    private static readonly Type MockServiceInterface = typeof(IMockAmazonService);
    private static readonly Type RegionRejectingInterface = typeof(IMockRegionRejectingService);

    private readonly string _profileDirectory = Path.Combine(Path.GetTempPath(), "localstack-endpoint-precedence-" + Guid.NewGuid().ToString("N"));
    private readonly MockAwsServiceEndpoint _endpoint = new();
    private readonly AwsEnvironmentScope _environment = new();

    public SessionEndpointPrecedenceTests()
    {
        Directory.CreateDirectory(_profileDirectory);
    }

    public static TheoryData<bool, bool> PathsAndModes => new() { { false, false }, { false, true }, { true, false }, { true, true } };

    public void Dispose()
    {
        _environment.Dispose();
        Directory.Delete(_profileDirectory, recursive: true);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Default_Mode_Without_Aws_Endpoint_Should_Keep_Proxy_And_RegionEndpoint(bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface);

        AssertDefaultMode(client.Config);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Service_Url_Setting_Should_Use_ServiceUrl_Sign_RegionName_And_Skip_Proxy(bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, serviceUrlSetting: true);

        AssertServiceUrlMode(client.Config);
    }

    [Theory, MemberData(nameof(PathsAndModes))]
    public void Profile_Endpoint_Url_Should_Win_Over_The_Client_Endpoint(bool byInterface, bool serviceUrlSetting)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, ProfileEndpointLine, serviceUrlSetting);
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
    public void Profile_Endpoint_Url_Should_Win_Over_The_Setting(bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, ProfileEndpointLine, serviceUrlSetting: true);

        Assert.NotEqual(_endpoint.ServiceUrl.AbsoluteUri, client.Config.ServiceURL, StringComparer.Ordinal);
        Assert.Equal(ProfileEndpoint, client.Config.ServiceURL);
        Assert.Equal(Region, client.Config.RegionEndpoint?.SystemName);
        Assert.Equal(Region, client.Config.AuthenticationRegion);
        Assert.True(string.IsNullOrEmpty(client.Config.ProxyHost));
    }

    [Theory, MemberData(nameof(PathsAndModes))]
    public void Ignore_Configured_Endpoint_Urls_Should_Keep_The_Client_Endpoint(bool byInterface, bool serviceUrlSetting)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, ProfileEndpointLine + "\nignore_configured_endpoint_urls = true", serviceUrlSetting);

        AssertClientEndpoint(client.Config, serviceUrlSetting);
    }

    [Theory, MemberData(nameof(PathsAndModes))]
    public void Explicit_Endpoint_Should_Force_Fips_And_DualStack_Off(bool byInterface, bool serviceUrlSetting)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, ProfileEndpointLine, serviceUrlSetting, configure: EnableFipsAndDualStack);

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
    public void Service_Url_Setting_Should_Force_Fips_And_DualStack_Off(bool byInterface)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, serviceUrlSetting: true, configure: EnableFipsAndDualStack);

        Assert.False(client.Config.UseFIPSEndpoint);
        Assert.False(client.Config.UseDualstackEndpoint);
        Assert.Equal(_endpoint.ServiceUrl.AbsoluteUri, client.Config.ServiceURL);
    }

    [Theory, MemberData(nameof(PathsAndModes))]
    public void Explicit_Endpoint_Should_Keep_Session_Credentials(bool byInterface, bool serviceUrlSetting)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface,
            ProfileEndpointLine + "\naws_access_key_id = profile-id\naws_secret_access_key = profile-secret", serviceUrlSetting);

        ImmutableCredentials credentials = client.AwsCredentials.GetCredentials();
        Assert.Equal("fixture-id", credentials.AccessKey);
        Assert.Equal("fixture-secret", credentials.SecretKey);
        Assert.Equal("fixture-token", credentials.Token);
    }

    [Theory, MemberData(nameof(PathsAndModes))]
    public void Preset_ServiceUrl_From_Injected_Reflection_Should_Not_Count_As_An_Aws_Standard_Endpoint(bool byInterface, bool serviceUrlSetting)
    {
        // The profile carries no endpoint, so only the injected helper's preset can supply one.
        using MockAmazonServiceClient client = CreateClient(byInterface, serviceUrlSetting: serviceUrlSetting, configure: config => config.ServiceURL = "http://preset:1/");

        AssertClientEndpoint(client.Config, serviceUrlSetting);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Blank_RegionName_With_Explicit_Endpoint_Should_Leave_Signing_Region_Unset(bool byInterface, bool profileEndpoint)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, profileEndpoint ? ProfileEndpointLine : string.Empty, serviceUrlSetting: true, regionName: string.Empty);

        Assert.Null(client.Config.AuthenticationRegion);
        Assert.Null(client.Config.RegionEndpoint);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Blank_RegionName_Without_The_Setting_Should_Throw(bool byInterface, bool profileEndpoint)
    {
        // A blank region is accepted only with the setting on, even when an AWS-standard endpoint would apply.
        Assert.Throws<MisconfiguredClientException>(() => CreateClient(byInterface, profileEndpoint ? ProfileEndpointLine : string.Empty, regionName: string.Empty));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Blank_RegionName_Should_Keep_The_Profile_Endpoint_When_RegionEndpoint_Is_Read(bool byInterface)
    {
        // The profile region would be the SDK's default region; reading RegionEndpoint must not probe it and drop the endpoint.
        using MockAmazonServiceClient client = CreateClient(byInterface, "region = us-west-2\n" + ProfileEndpointLine, serviceUrlSetting: true, regionName: string.Empty);

        Assert.Equal(ProfileEndpoint, client.Config.ServiceURL);
        Assert.Null(client.Config.RegionEndpoint);
        Assert.Equal(ProfileEndpoint, client.Config.ServiceURL);
    }

    [Theory, MemberData(nameof(PathsAndModes))]
    public void Empty_Service_Specific_Profile_Endpoint_Should_Fall_Back_To_The_Client_Endpoint(bool byInterface, bool serviceUrlSetting)
    {
        // The SDK resolves an empty endpoint value to an empty ServiceURL, which its endpoint rules reject.
        using MockAmazonServiceClient client = CreateClient(byInterface, "services = svc\n[services svc]\nmock_amazon_service =\n  endpoint_url =", serviceUrlSetting);

        AssertClientEndpoint(client.Config, serviceUrlSetting);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Fips_Pseudo_Region_Should_Sign_Explicit_Endpoints_With_The_Normalized_Region(bool byInterface)
    {
        // The SDK maps a fips- pseudo region to its base region when RegionEndpoint is set, so both modes sign for us-west-2.
        using MockAmazonServiceClient explicitClient = CreateClient(byInterface, serviceUrlSetting: true, regionName: "fips-us-west-2");
        using MockAmazonServiceClient proxyClient = CreateClient(byInterface, regionName: "fips-us-west-2");

        Assert.Equal("us-west-2", explicitClient.Config.AuthenticationRegion);
        Assert.False(explicitClient.Config.UseFIPSEndpoint);
        Assert.Equal("us-west-2", proxyClient.Config.RegionEndpoint.SystemName);
    }

    [Theory]
    [InlineData("my-region", false, false)]
    [InlineData("my-region", true, false)]
    [InlineData("my-region", false, true)]
    [InlineData("my-region", true, true)]
    [InlineData("UPPER", false, false)]
    [InlineData("UPPER", true, true)]
    public void Unknown_But_Valid_RegionName_Should_Be_Accepted_In_Both_Modes(string regionName, bool byInterface, bool serviceUrlSetting)
    {
        using MockAmazonServiceClient client = CreateClient(byInterface, serviceUrlSetting: serviceUrlSetting, regionName: regionName);

        Assert.Equal(regionName, serviceUrlSetting ? client.Config.AuthenticationRegion : client.Config.RegionEndpoint.SystemName);
    }

    [Theory]
    [InlineData("bad_region", false, false)]
    [InlineData("bad_region", true, false)]
    [InlineData("bad_region", false, true)]
    [InlineData("bad_region", true, true)]
    [InlineData("not a label", false, true)]
    [InlineData("-lead", true, true)]
    [InlineData("a..b", false, false)]
    [InlineData("x/y", true, true)]
    public void RegionName_That_Is_Not_A_Host_Label_Should_Throw_In_Both_Modes(string regionName, bool byInterface, bool serviceUrlSetting)
    {
        // The region must be valid in every mode, because it is the signing region of an explicit endpoint.
        var exception = Assert.Throws<AmazonClientException>(() => CreateClient(byInterface, serviceUrlSetting: serviceUrlSetting, regionName: regionName));

        Assert.Contains($"'{regionName}'", exception.Message, StringComparison.Ordinal);
    }

    [Theory, MemberData(nameof(PathsAndModes))]
    public void RegionName_That_Is_Not_A_Host_Label_Should_Throw_With_A_Profile_Endpoint_In_Both_Modes(bool byInterface, bool serviceUrlSetting)
    {
        // The RegionEndpoint setter rejects the name before the AWS-standard endpoint is read, so the profile does not rescue it.
        var exception = Assert.Throws<AmazonClientException>(() =>
            CreateClient(byInterface, ProfileEndpointLine, serviceUrlSetting, regionName: "bad_region"));

        Assert.Contains("'bad_region'", exception.Message, StringComparison.Ordinal);
    }

    [Theory, MemberData(nameof(PathsAndModes))]
    public void RegionName_That_Is_Not_A_Host_Label_Should_Throw_For_A_Client_That_Rejects_RegionEndpoint_In_Both_Modes(bool byInterface, bool serviceUrlSetting)
    {
        var exception = Assert.Throws<AmazonClientException>(() => CreateRegionRejectingClient(byInterface, serviceUrlSetting: serviceUrlSetting, regionName: "bad_region"));

        Assert.Contains("'bad_region'", exception.Message, StringComparison.Ordinal);
    }

    [Theory, MemberData(nameof(PathsAndModes))]
    public void Client_That_Rejects_RegionEndpoint_Should_Get_The_Service_Url_In_Both_Modes(bool byInterface, bool serviceUrlSetting)
    {
        // The double is outside the service catalog; the SDK's own Validate() contract identifies it.
        using MockRegionRejectingServiceClient client = CreateRegionRejectingClient(byInterface, serviceUrlSetting: serviceUrlSetting);

        AssertServiceUrlMode(client.Config);
    }

    [Theory, MemberData(nameof(PathsAndModes))]
    public void Client_That_Rejects_RegionEndpoint_Should_Keep_An_Aws_Standard_Endpoint_Without_A_Region(bool byInterface, bool serviceUrlSetting)
    {
        using MockRegionRejectingServiceClient client = CreateRegionRejectingClient(byInterface, ProfileEndpointLine, serviceUrlSetting);

        Assert.Equal(ProfileEndpoint, client.Config.ServiceURL);
        Assert.Null(client.Config.RegionEndpoint);
        Assert.Equal(Region, client.Config.AuthenticationRegion);
        Assert.True(string.IsNullOrEmpty(client.Config.ProxyHost));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Binary_Shim_Should_Use_ServiceUrl_When_Either_Call_Or_Setting_Is_True(bool call, bool setting)
    {
        ISession session = CreateSession(string.Empty, setting, Region, configure: null);
        using AmazonServiceClient client = CallBinaryShim(session, call);

        AssertServiceUrlMode(client.Config);
    }

    [Fact]
    public void Binary_Shim_With_False_And_Setting_Off_Should_Match_Parameterless_Proxy_Mode()
    {
        Session session = CreateSession(string.Empty, serviceUrlSetting: false, Region, configure: null);
        using AmazonServiceClient shim = CallBinaryShim(session, call: false);
        using AmazonServiceClient parameterless = session.CreateClientByInterface<IMockAmazonService>();

        AssertDefaultMode(shim.Config);
        AssertDefaultMode(parameterless.Config);
    }

    [Fact]
    public void Binary_Shim_With_True_Should_Allow_A_Blank_RegionName()
    {
        ISession session = CreateSession(string.Empty, serviceUrlSetting: false, string.Empty, configure: null);
        using AmazonServiceClient client = CallBinaryShim(session, call: true);

        Assert.Equal(_endpoint.ServiceUrl.AbsoluteUri, client.Config.ServiceURL);
        Assert.Null(client.Config.AuthenticationRegion);
        Assert.Null(client.Config.RegionEndpoint);
    }

    [Fact]
    public void Aws_Standard_Endpoint_Should_Win_Over_The_Binary_Shim()
    {
        ISession session = CreateSession(ProfileEndpointLine, serviceUrlSetting: false, Region, configure: null);
        using AmazonServiceClient client = CallBinaryShim(session, call: true);

        Assert.Equal(ProfileEndpoint, client.Config.ServiceURL);
        Assert.Equal(Region, client.Config.RegionEndpoint.SystemName);
        Assert.Equal(Region, client.Config.AuthenticationRegion);
        Assert.True(string.IsNullOrEmpty(client.Config.ProxyHost));
    }

    [Fact]
    public static void Binary_Shim_Should_Be_Obsolete_And_Hidden_Without_A_Public_Session_Overload()
    {
        MethodInfo shim = GetBinaryShim();
        var obsolete = shim.GetCustomAttribute<ObsoleteAttribute>();
        Assert.NotNull(obsolete);
        Assert.Equal("Kept only so LocalStack.Client.Extensions 3.0.x binaries keep working; removed in 4.0.0. Use LocalStack:Config:UseServiceUrl instead.", obsolete.Message);
        Assert.False(obsolete.IsError);
        Assert.Equal(EditorBrowsableState.Never, shim.GetCustomAttribute<EditorBrowsableAttribute>()?.State);
        ParameterInfo parameter = Assert.Single(shim.GetParameters());
        Assert.Equal("useServiceUrl", parameter.Name);
        Assert.False(Assert.IsType<bool>(parameter.DefaultValue));
        Assert.Null(typeof(Session).GetMethod(nameof(ISession.CreateClientByInterface), [typeof(bool)]));
    }

    // Bind the legacy member by signature so the same tests run against the pre-shim Core and need no obsolete-warning suppression.
    private static MethodInfo GetBinaryShim()
    {
        MethodInfo? shim = typeof(ISession).GetMethod(nameof(ISession.CreateClientByInterface), [typeof(bool)]);
        Assert.NotNull(shim);
        return shim;
    }

    private static AmazonServiceClient CallBinaryShim(ISession session, bool call)
    {
        MethodInfo method = GetBinaryShim().MakeGenericMethod(typeof(IMockAmazonService));
        var createClient = (Func<bool, AmazonServiceClient>)Delegate.CreateDelegate(typeof(Func<bool, AmazonServiceClient>), session, method);
        return createClient(call);
    }

    private static void EnableFipsAndDualStack(ClientConfig config)
    {
        config.UseFIPSEndpoint = true;
        config.UseDualstackEndpoint = true;
    }

    private void AssertClientEndpoint(IClientConfig config, bool serviceUrlSetting)
    {
        if (serviceUrlSetting)
        {
            AssertServiceUrlMode(config);
        }
        else
        {
            AssertDefaultMode(config);
        }
    }

    private void AssertDefaultMode(IClientConfig config)
    {
        Assert.Null(config.ServiceURL);
        Assert.Equal(_endpoint.Host, config.ProxyHost);
        Assert.Equal(_endpoint.Port, config.ProxyPort);
        Assert.Equal(Region, config.RegionEndpoint.SystemName);
        Assert.Null(config.AuthenticationRegion);
    }

    private void AssertServiceUrlMode(IClientConfig config)
    {
        Assert.Equal(_endpoint.ServiceUrl.AbsoluteUri, config.ServiceURL);
        Assert.Equal(Region, config.AuthenticationRegion);
        Assert.True(string.IsNullOrEmpty(config.ProxyHost));
        Assert.Null(config.RegionEndpoint);
        Assert.True(config.DisableHostPrefixInjection);
        Assert.False(config.UseFIPSEndpoint);
        Assert.False(config.UseDualstackEndpoint);
    }

    private MockAmazonServiceClient CreateClient(bool byInterface, string profileBody = "", bool serviceUrlSetting = false, string regionName = Region,
                                                 Action<ClientConfig>? configure = null) =>
        Assert.IsType<MockAmazonServiceClient>(Create(byInterface, MockServiceInterface, typeof(MockAmazonServiceClient), profileBody, serviceUrlSetting, regionName,
            configure));

    private MockRegionRejectingServiceClient CreateRegionRejectingClient(bool byInterface, string profileBody = "", bool serviceUrlSetting = false,
                                                                          string regionName = Region) =>
        Assert.IsType<MockRegionRejectingServiceClient>(Create(byInterface, RegionRejectingInterface, typeof(MockRegionRejectingServiceClient), profileBody,
            serviceUrlSetting, regionName, configure: null));

    private AmazonServiceClient Create(bool byInterface, Type serviceInterface, Type implementation, string profileBody, bool serviceUrlSetting, string regionName,
                                       Action<ClientConfig>? configure)
    {
        Session session = CreateSession(profileBody, serviceUrlSetting, regionName, configure);
        return byInterface ? session.CreateClientByInterface(serviceInterface) : session.CreateClientByImplementation(implementation);
    }

    private Session CreateSession(string profileBody, bool serviceUrlSetting, string regionName, Action<ClientConfig>? configure)
    {
        var reflection = new ProfileReflection(WriteProfile(profileBody), configure);
        var config = new Mock<IConfig>(MockBehavior.Strict);
        config.Setup(c => c.GetAwsServiceEndpoint(MockServiceMetadata.MockServiceId)).Returns(_endpoint);
        config.Setup(c => c.GetConfigOptions())
              .Returns(new ConfigOptions(Constants.LocalStackHost, Constants.UseSsl, Constants.UseLegacyPorts, Constants.EdgePort, serviceUrlSetting));
        return new Session(new SessionOptions("fixture-id", "fixture-secret", "fixture-token", regionName), config.Object, reflection);
    }

    private Profile WriteProfile(string body)
    {
        // The SDK treats the profile location as a credentials file and reads profile settings from the sibling config file.
        string directory = Path.Combine(_profileDirectory, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string credentials = Path.Combine(directory, "credentials");
        File.WriteAllText(credentials, string.Empty);
        File.WriteAllText(Path.Combine(directory, "config"), "[profile p3]\n" + body + "\n");

        return new Profile("p3", credentials);
    }

    /// <summary>Returns the mock configurations with a profile, as an application's customized helper could.</summary>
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

        // The mock clients have no SDK service metadata field for the default helper to read.
        public IServiceMetadata ExtractServiceMetadata<TClient>() where TClient : AmazonServiceClient => new MockServiceMetadata();

        public IServiceMetadata ExtractServiceMetadata(Type clientType) => new MockServiceMetadata();

        public ClientConfig CreateClientConfig<TClient>() where TClient : AmazonServiceClient => CreateClientConfig(typeof(TClient));

        public ClientConfig CreateClientConfig(Type clientType)
        {
            ClientConfig config = clientType == typeof(MockRegionRejectingServiceClient)
                ? new MockRegionRejectingClientConfig()
                : MockClientConfig.CreateDefaultMockClientConfig();
            config.Profile = _profile;
            _configure?.Invoke(config);

            return config;
        }

        public bool SetForcePathStyle(ClientConfig clientConfig, bool value = true) => _inner.SetForcePathStyle(clientConfig, value);

        public void SetClientRegion(AmazonServiceClient amazonServiceClient, string systemName) => _inner.SetClientRegion(amazonServiceClient, systemName);
    }
}
