using LocalStack.Client.Integration.Tests.SdkContract;
using Moq;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// Pins that the library's check for a configuration that rejects <c>RegionEndpoint</c> leaves the live client configuration
/// alone. <c>AmazonS3Config.Validate()</c> switches on <c>UseAccelerateEndpoint</c> for an accelerate service URL; run on the
/// live configuration, which already forces path style, it made the client constructor's own <c>Validate()</c> throw "S3
/// accelerate is not compatible with Path style requests". The plain SDK validates once and creates the client.
/// </summary>
/// <remarks>Nothing is sent. The cases set <c>AWS_ENDPOINT_URL_S3</c> through <see cref="RegionTestEnvironment" />.</remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class RegionRejectionProbeTests : IDisposable
{
    private const string EmulatedHost = "library-endpoint";
    private const string RejectedRegion = "eu-central-1";
    private const string AcceptedRegion = "us-east-1";
    private const string AccelerateEndpoint = "https://s3-accelerate.amazonaws.com";

    private readonly RegionTestEnvironment _environment = new();

    public static TheoryData<bool> Modes => new() { false, true };

    public void Dispose() => _environment.Dispose();

    [Theory, MemberData(nameof(Modes))]
    public void Accelerate_Standard_Endpoint_Should_Create_The_Client_As_The_Plain_Sdk_Does(bool serviceUrlSetting)
    {
        RegionTestEnvironment.Set("AWS_ENDPOINT_URL_S3", AccelerateEndpoint);
        using var plain = new AmazonS3Client(new BasicAWSCredentials("plain-id", "plain-secret"), new AmazonS3Config
        {
            RegionEndpoint = RegionEndpoint.EUCentral1, ForcePathStyle = true, Profile = _environment.EmptyProfile(),
        });
        var session = new Session(new SessionOptions("probe-id", "probe-secret", "probe-token", "eu-central-1"),
            new Config(new ConfigOptions("library-endpoint", useSsl: false, edgePort: 4566, useServiceUrl: serviceUrlSetting)),
            new ProfileSessionReflection(_environment.EmptyProfile()));

        using AmazonServiceClient library = session.CreateClientByInterface<IAmazonS3>();

        var plainConfig = (AmazonS3Config)plain.Config;
        var libraryConfig = (AmazonS3Config)library.Config;
        Assert.Equal(plainConfig.ServiceURL, libraryConfig.ServiceURL);
        Assert.Equal(plainConfig.UseAccelerateEndpoint, libraryConfig.UseAccelerateEndpoint);
        Assert.True(libraryConfig.ForcePathStyle);
    }

    [Fact]
    public void Configuration_With_A_Required_Constructor_Argument_Should_Still_Create_The_Client()
    {
        var config = new ArgumentS3Config(_environment.EmptyProfile());
        using AmazonS3Client client = CreateClient(config, RejectedRegion);

        Assert.Same(config, client.Config);
        Assert.Equal(RejectedRegion, client.Config.RegionEndpoint?.SystemName);
        Assert.Equal(EmulatedHost, client.Config.ProxyHost);
    }

    [Theory, InlineData("us-gov-west-1-fips", "us-gov-west-1"), InlineData("bedrock-fips-ca-central-1", "bedrock-ca-central-1")]
    public void SetClientRegion_Should_Normalize_A_Fips_Region_When_The_Configuration_Requires_A_Constructor_Argument(string fipsRegion, string signingRegion)
    {
        const string endpoint = "http://region-fallback:4566/";
        RegionTestEnvironment.Set("AWS_ENDPOINT_URL_S3", endpoint);
        var config = new ArgumentS3Config(_environment.EmptyProfile());
        using AmazonS3Client client = CreateClient(config, RejectedRegion);

        new Utils.SessionReflection().SetClientRegion(client, fipsRegion);

        Assert.Equal(signingRegion, client.Config.AuthenticationRegion);
        Assert.Equal(endpoint, client.Config.ServiceURL);
        Assert.Equal(RejectedRegion, client.Config.RegionEndpoint?.SystemName);
        Assert.False(client.Config.UseFIPSEndpoint);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void A_Configuration_Should_Reject_Only_Its_Unsupported_Region_In_Both_Orders(bool rejectedFirst)
    {
        // Separate types give both orders a cold cache.
        if (rejectedFirst)
        {
            AssertServiceUrlClient<RegionSensitiveS3Config<string>>(RejectedRegion);
            AssertProxyClient<RegionSensitiveS3Config<string>>(AcceptedRegion);
        }
        else
        {
            AssertProxyClient<RegionSensitiveS3Config<int>>(AcceptedRegion);
            AssertServiceUrlClient<RegionSensitiveS3Config<int>>(RejectedRegion);
        }
    }

    private void AssertProxyClient<TConfig>(string region) where TConfig : AmazonS3Config, new()
    {
        using AmazonS3Client client = CreateClient(new TConfig { Profile = _environment.EmptyProfile() }, region);

        Assert.Equal(region, client.Config.RegionEndpoint?.SystemName);
        Assert.Equal(EmulatedHost, client.Config.ProxyHost);
        Assert.Null(client.Config.ServiceURL);
    }

    private void AssertServiceUrlClient<TConfig>(string region) where TConfig : AmazonS3Config, new()
    {
        using AmazonS3Client client = CreateClient(new TConfig { Profile = _environment.EmptyProfile() }, region);

        Assert.Equal($"http://{EmulatedHost}:4566/", client.Config.ServiceURL);
        Assert.Equal(region, client.Config.AuthenticationRegion);
        Assert.Null(client.Config.RegionEndpoint);
        Assert.True(string.IsNullOrEmpty(client.Config.ProxyHost));
    }

    private static AmazonS3Client CreateClient(AmazonS3Config config, string region)
    {
        var metadata = new Utils.SessionReflection().ExtractServiceMetadata<AmazonS3Client>();
        var reflection = new Mock<ISessionReflection>();
        reflection.Setup(helper => helper.ExtractServiceMetadata(It.Is<System.Type>(type => type == typeof(AmazonS3Client)))).Returns(metadata);
        reflection.Setup(helper => helper.CreateClientConfig(It.Is<System.Type>(type => type == typeof(AmazonS3Client)))).Returns(config);
        var session = new Session(new SessionOptions("probe-id", "probe-secret", "probe-token", region),
            new Config(new ConfigOptions(EmulatedHost)), reflection.Object);
        return session.CreateClientByImplementation<AmazonS3Client>();
    }

    private sealed class ArgumentS3Config : AmazonS3Config
    {
        public ArgumentS3Config(Profile profile) => Profile = profile;
    }

    private sealed class RegionSensitiveS3Config<TOrder> : AmazonS3Config
    {
        public override void Validate()
        {
            if (string.Equals(RegionEndpoint?.SystemName, RejectedRegion, StringComparison.Ordinal))
            {
                throw new AmazonClientException($"The {typeof(TOrder).Name} probe configuration requires a service URL in {RejectedRegion}.");
            }

            base.Validate();
        }
    }
}
