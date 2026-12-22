using Amazon.Runtime.Internal;
using Amazon.Runtime.Internal.Util;

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>
/// Pins the AWS SDK behavior that the library's endpoint precedence (ADR 0005) relies on: how a plain SDK client
/// configuration resolves <see cref="ClientConfig.ServiceURL" /> from the standard endpoint settings. These tests use only
/// the AWS SDK, never <c>Session</c>, so a failure names the SDK assumption that changed.
/// </summary>
/// <remarks>
/// The cases change process environment variables, so they run in a collection that never runs in parallel with other
/// tests. Each test saves the variables it can touch, clears them, and restores them on dispose without reading their
/// values; clearing <c>AWS_CONFIG_FILE</c> keeps the SDK reading the temporary profile's sibling config file. Each case
/// builds a fresh configuration with a temporary profile, so the user's shared config files are never read for endpoints.
/// Every test starts in a <see cref="CultureScope" />, because the SDK derives the variable name and profile key with
/// culture-sensitive casing (https://github.com/aws/aws-sdk-net/issues/4607). <see cref="ClientConfig.IgnoreConfiguredEndpointUrls" />
/// otherwise comes from the SDK's process-wide <see cref="FallbackInternalConfigurationFactory" /> cache, so every case pins
/// it to false.
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class AwsStandardEndpointContractTests : IDisposable
{
    private const string GlobalVariable = "AWS_ENDPOINT_URL";
    private const string S3Variable = "AWS_ENDPOINT_URL_S3";
    private const string IotDataVariable = "AWS_ENDPOINT_URL_IOT_DATA_PLANE";

    // The temporary directory comes first, so a failure there cannot leave the variables cleared.
    private readonly TemporaryProfiles _profiles = new();
    private readonly ProcessEnvironmentScope _environment = ProcessEnvironmentScope.ForEndpointTests();

    public void Dispose()
    {
        _environment.Dispose();
        _profiles.Dispose();
    }

    public static TheoryData<string> Services => new() { "S3", "IoT Data Plane" };

    [Theory, MemberData(nameof(Services))]
    public void Service_Id_Should_Derive_The_Service_Specific_Variable_Name(string serviceId)
    {
        using var culture = new CultureScope();
        (string variable, string profileKey) = ExpectedNames(serviceId);
        ClientConfig config = CreateConfig(serviceId);
        Environment.SetEnvironmentVariable(variable, "http://service-host:4566");

        Assert.Equal(serviceId, config.ServiceId);
        Assert.Equal(variable, TransformServiceId.TransformServiceIdToEnvVariable(serviceId));
        Assert.Equal(profileKey, TransformServiceId.TransformServiceIdToConfigVariable(serviceId));
        Assert.Equal("http://service-host:4566/", Resolve(config));
        Assert.Null(Resolve(CreateConfig(OtherService(serviceId))));
    }

    [Theory, MemberData(nameof(Services))]
    public void Profile_Service_Endpoint_Should_Apply_Without_Variables(string serviceId)
    {
        using var culture = new CultureScope();
        string profileKey = ExpectedNames(serviceId).ProfileKey;
        ClientConfig config = CreateConfig(serviceId, $"services = svc\n[services svc]\n{profileKey} =\n  endpoint_url = http://profile-service-host:4566");

        Assert.Equal("http://profile-service-host:4566/", Resolve(config));
    }

    [Theory, MemberData(nameof(Services))]
    public void Profile_Ignore_Setting_Should_Turn_Off_That_Profiles_Endpoints(string serviceId)
    {
        using var culture = new CultureScope();
        string profileKey = ExpectedNames(serviceId).ProfileKey;
        // Both profiles share one file and one services section; only the flag differs, so the control proves the file was read.
        Func<string, Profile> profiles = _profiles.Profiles(
            "[profile control]\nendpoint_url = http://profile-global-host:4566\nservices = svc\n" +
            "[profile ignoring]\nignore_configured_endpoint_urls = true\nendpoint_url = http://profile-global-host:4566\nservices = svc\n" +
            $"[services svc]\n{profileKey} =\n  endpoint_url = http://profile-service-host:4566\n");

        Assert.Equal("http://profile-service-host:4566/", Resolve(CreateConfigWith(serviceId, profiles("control"))));
        Assert.Null(Resolve(CreateConfigWith(serviceId, profiles("ignoring"))));
    }

    [Theory, MemberData(nameof(Services))]
    public void Empty_Endpoint_Setting_Should_Resolve_To_An_Empty_ServiceUrl(string serviceId)
    {
        using var culture = new CultureScope();
        string profileKey = ExpectedNames(serviceId).ProfileKey;
        // If this fails because the SDK now treats an empty value as unset, Session.ApplyEndpoint may no longer need to set
        // RegionEndpoint again for an empty ServiceURL; see ADR 0005, step 7.
        Assert.Equal(string.Empty, Resolve(CreateConfig(serviceId, $"services = svc\n[services svc]\n{profileKey} =\n  endpoint_url =")));

        // .NET Framework removes a variable that is set to an empty string, so only the profile can express it there.
        Environment.SetEnvironmentVariable(GlobalVariable, string.Empty);
        Assert.Equal(Environment.GetEnvironmentVariable(GlobalVariable), Resolve(CreateConfig(serviceId)));
    }

    // Written out independently of the SDK. The SDK derives both names in TransformServiceId.TransformServiceIdToEnvVariable
    // and TransformServiceIdToConfigVariable (sdk/src/Core/Amazon.Runtime/Internal/Util/TransformServiceId.cs at tag 4.1.5.0):
    // the AWS_ENDPOINT_URL_ prefix plus the ServiceId upper-cased, or the ServiceId lower-cased, with spaces turned into '_'.
    // AmazonIotDataConfig.ServiceId is "IoT Data Plane".
    private static (string Variable, string ProfileKey) ExpectedNames(string serviceId) =>
        string.Equals(serviceId, "S3", StringComparison.Ordinal) ? (S3Variable, "s3") : (IotDataVariable, "iot_data_plane");

    private static string OtherService(string serviceId) => string.Equals(serviceId, "S3", StringComparison.Ordinal) ? "IoT Data Plane" : "S3";

    // The library sets the region before its first ServiceURL read; the read runs the SDK's lazy resolution once.
    private static string? Resolve(ClientConfig config)
    {
        config.RegionEndpoint = RegionEndpoint.EUCentral1;
        return config.ServiceURL;
    }

    private ClientConfig CreateConfig(string serviceId, string profileBody = "") => CreateConfigWith(serviceId, _profiles.Write(profileBody));

    private static ClientConfig CreateConfigWith(string serviceId, Profile profile)
    {
        ClientConfig config = string.Equals(serviceId, "S3", StringComparison.Ordinal) ? new AmazonS3Config() : new AmazonIotDataConfig();
        config.Profile = profile;
        config.IgnoreConfiguredEndpointUrls = false;

        return config;
    }
}
