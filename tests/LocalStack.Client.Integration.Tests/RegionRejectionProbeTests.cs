using LocalStack.Client.Integration.Tests.SdkContract;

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
            new Config(new ConfigOptions("library-endpoint", useSsl: false, useLegacyPorts: false, edgePort: 4566, useServiceUrl: serviceUrlSetting)),
            new ProfileSessionReflection(_environment.EmptyProfile()));

        using AmazonServiceClient library = session.CreateClientByInterface<IAmazonS3>();

        var plainConfig = (AmazonS3Config)plain.Config;
        var libraryConfig = (AmazonS3Config)library.Config;
        Assert.Equal(plainConfig.ServiceURL, libraryConfig.ServiceURL);
        Assert.Equal(plainConfig.UseAccelerateEndpoint, libraryConfig.UseAccelerateEndpoint);
        Assert.True(libraryConfig.ForcePathStyle);
    }
}
