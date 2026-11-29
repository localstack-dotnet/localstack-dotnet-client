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
/// culture-sensitive casing. <see cref="ClientConfig.IgnoreConfiguredEndpointUrls" /> otherwise comes from the SDK's process-wide
/// <see cref="FallbackInternalConfigurationFactory" /> cache, so every case pins it to false except the one that tests the
/// variable, which calls <see cref="FallbackInternalConfigurationFactory.Reset" /> after setting it; dispose resets the cache
/// again after restoring the variables.
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class AwsStandardEndpointContractTests : IDisposable
{
    private const string GlobalVariable = "AWS_ENDPOINT_URL";
    private const string IgnoreVariable = "AWS_IGNORE_CONFIGURED_ENDPOINT_URLS";
    private const string S3Variable = "AWS_ENDPOINT_URL_S3";
    private const string IotDataVariable = "AWS_ENDPOINT_URL_IOT_DATA_PLANE";
    private const string ProfileVariable = "AWS_PROFILE";
    private const string ConfigFileVariable = "AWS_CONFIG_FILE";

    // AWS_SHARED_CREDENTIALS_FILE is not listed: the SDK reads it only for its default credentials path, which an explicit
    // Profile location replaces.
    private static readonly string[] TouchedVariables = [GlobalVariable, IgnoreVariable, S3Variable, IotDataVariable, ProfileVariable, ConfigFileVariable];

    // The temporary directory comes first, so a failure there cannot leave the variables cleared.
    private readonly TemporaryProfiles _profiles = new();
    private readonly ProcessEnvironmentScope _environment = new(TouchedVariables);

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
    public void Service_Specific_Variable_Should_Win_Over_The_Global_Variable(string serviceId)
    {
        using var culture = new CultureScope();
        string variable = ExpectedNames(serviceId).Variable;
        Environment.SetEnvironmentVariable(GlobalVariable, "http://global-host:4566");
        Environment.SetEnvironmentVariable(variable, "http://service-host:4566");

        Assert.Equal("http://service-host:4566/", Resolve(CreateConfig(serviceId)));
        Assert.Equal("http://global-host:4566/", Resolve(CreateConfig(OtherService(serviceId))));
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
    public void Profile_Global_Endpoint_Should_Apply_Without_Variables(string serviceId)
    {
        using var culture = new CultureScope();

        Assert.Equal("http://profile-global-host:4566/", Resolve(CreateConfig(serviceId, "endpoint_url = http://profile-global-host:4566")));
    }

    [Theory, MemberData(nameof(Services))]
    public void Profile_Service_Endpoint_Should_Win_Over_The_Profile_Global_Endpoint(string serviceId)
    {
        using var culture = new CultureScope();
        string profileKey = ExpectedNames(serviceId).ProfileKey;
        ClientConfig config = CreateConfig(serviceId,
            $"endpoint_url = http://profile-global-host:4566\nservices = svc\n[services svc]\n{profileKey} =\n  endpoint_url = http://profile-service-host:4566");

        Assert.Equal("http://profile-service-host:4566/", Resolve(config));
    }

    [Theory, MemberData(nameof(Services))]
    public void Variables_Should_Win_Over_The_Profile(string serviceId)
    {
        using var culture = new CultureScope();
        string variable = ExpectedNames(serviceId).Variable;
        string profileKey = ExpectedNames(serviceId).ProfileKey;
        string profile = $"endpoint_url = http://profile-global-host:4566\nservices = svc\n[services svc]\n{profileKey} =\n  endpoint_url = http://profile-service-host:4566";
        Environment.SetEnvironmentVariable(GlobalVariable, "http://global-host:4566");
        Assert.Equal("http://global-host:4566/", Resolve(CreateConfig(serviceId, profile)));

        Environment.SetEnvironmentVariable(variable, "http://service-host:4566");
        Assert.Equal("http://service-host:4566/", Resolve(CreateConfig(serviceId, profile)));
    }

    [Theory, MemberData(nameof(Services))]
    public void Ignore_Variable_Should_Turn_Off_Every_Endpoint_Setting(string serviceId)
    {
        using var culture = new CultureScope();
        string variable = ExpectedNames(serviceId).Variable;
        string profileKey = ExpectedNames(serviceId).ProfileKey;
        Environment.SetEnvironmentVariable(GlobalVariable, "http://global-host:4566");
        Environment.SetEnvironmentVariable(variable, "http://service-host:4566");
        Environment.SetEnvironmentVariable(IgnoreVariable, "true");
        // IgnoreConfiguredEndpointUrls reads the SDK's process-wide cache of environment and default-profile settings.
        FallbackInternalConfigurationFactory.Reset();

        ClientConfig config = CreateConfig(serviceId,
            $"endpoint_url = http://profile-global-host:4566\nservices = svc\n[services svc]\n{profileKey} =\n  endpoint_url = http://profile-service-host:4566",
            pinIgnoreToFalse: false);

        Assert.True(config.IgnoreConfiguredEndpointUrls);
        Assert.Null(Resolve(config));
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

        Assert.Equal("http://profile-service-host:4566/", Resolve(CreateConfigWith(serviceId, profiles("control"), pinIgnoreToFalse: true)));
        Assert.Null(Resolve(CreateConfigWith(serviceId, profiles("ignoring"), pinIgnoreToFalse: true)));
    }

    [Theory, MemberData(nameof(Services))]
    public void Profile_Ignore_Setting_Should_Not_Turn_Off_The_Variables(string serviceId)
    {
        using var culture = new CultureScope();
        string variable = ExpectedNames(serviceId).Variable;
        // The flag of a profile given through ClientConfig.Profile drops only that profile's endpoints. The SDK reads the
        // switch for the variables from the environment and the default profile, which this temporary profile is not.
        Environment.SetEnvironmentVariable(variable, "http://service-host:4566");

        ClientConfig config = CreateConfig(serviceId, "ignore_configured_endpoint_urls = true\nendpoint_url = http://profile-global-host:4566");

        Assert.Equal("http://service-host:4566/", Resolve(config));
    }

    [Theory, MemberData(nameof(Services))]
    public void Empty_Global_Variable_Should_Resolve_To_An_Empty_ServiceUrl(string serviceId)
    {
        using var culture = new CultureScope();
        // If this fails because the SDK now treats an empty value as unset, the empty-ServiceURL reapply (A1) in
        // Session.ApplyEndpoint may be removable; see ADR 0005, step 6.
        Environment.SetEnvironmentVariable(GlobalVariable, string.Empty);
        if (Environment.GetEnvironmentVariable(GlobalVariable) is null)
        {
            Assert.Skip("This platform removes a process environment variable that is set to an empty string, so it cannot hold an empty AWS_ENDPOINT_URL.");
        }

        Assert.Equal(string.Empty, Resolve(CreateConfig(serviceId)));
    }

    [Theory, MemberData(nameof(Services))]
    public void Empty_Profile_Service_Endpoint_Should_Resolve_To_An_Empty_ServiceUrl(string serviceId)
    {
        using var culture = new CultureScope();
        string profileKey = ExpectedNames(serviceId).ProfileKey;
        // The same contract through a profile, which every platform can express. See the comment on the variable case.
        ClientConfig config = CreateConfig(serviceId, $"services = svc\n[services svc]\n{profileKey} =\n  endpoint_url =");

        Assert.Equal(string.Empty, Resolve(config));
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

    private ClientConfig CreateConfig(string serviceId, string profileBody = "", bool pinIgnoreToFalse = true) =>
        CreateConfigWith(serviceId, _profiles.Write(profileBody), pinIgnoreToFalse);

    private static ClientConfig CreateConfigWith(string serviceId, Profile profile, bool pinIgnoreToFalse)
    {
        ClientConfig config = string.Equals(serviceId, "S3", StringComparison.Ordinal) ? new AmazonS3Config() : new AmazonIotDataConfig();
        config.Profile = profile;
        if (pinIgnoreToFalse)
        {
            config.IgnoreConfiguredEndpointUrls = false;
        }

        return config;
    }
}
