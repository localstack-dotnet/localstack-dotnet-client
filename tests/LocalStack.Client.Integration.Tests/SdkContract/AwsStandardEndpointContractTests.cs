using System.Collections.Generic;
using System.IO;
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
/// values. Each case builds a fresh configuration with a temporary profile, so the user's shared config files are never
/// read for endpoints. <see cref="ClientConfig.IgnoreConfiguredEndpointUrls" /> otherwise comes from the SDK's process-wide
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

    private static readonly string[] TouchedVariables = [GlobalVariable, IgnoreVariable, S3Variable, IotDataVariable, ProfileVariable];

    private readonly Dictionary<string, string?> _saved = new(StringComparer.Ordinal);
    private readonly string _profileDirectory = Path.Combine(Path.GetTempPath(), "localstack-sdk-contract-" + Guid.NewGuid().ToString("N"));

    public AwsStandardEndpointContractTests()
    {
        foreach (string variable in TouchedVariables)
        {
            _saved[variable] = Environment.GetEnvironmentVariable(variable);
            Environment.SetEnvironmentVariable(variable, null);
        }

        Directory.CreateDirectory(_profileDirectory);
    }

    public void Dispose()
    {
        foreach (KeyValuePair<string, string?> saved in _saved)
        {
            Environment.SetEnvironmentVariable(saved.Key, saved.Value);
        }

        FallbackInternalConfigurationFactory.Reset();
        Directory.Delete(_profileDirectory, recursive: true);
    }

    public static TheoryData<string> Services => new() { "S3", "IoT Data Plane" };

    [Theory, MemberData(nameof(Services))]
    public void Service_Id_Should_Derive_The_Service_Specific_Variable_Name(string serviceId)
    {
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
        string variable = ExpectedNames(serviceId).Variable;
        Environment.SetEnvironmentVariable(GlobalVariable, "http://global-host:4566");
        Environment.SetEnvironmentVariable(variable, "http://service-host:4566");

        Assert.Equal("http://service-host:4566/", Resolve(CreateConfig(serviceId)));
        Assert.Equal("http://global-host:4566/", Resolve(CreateConfig(OtherService(serviceId))));
    }

    [Theory, MemberData(nameof(Services))]
    public void Profile_Service_Endpoint_Should_Apply_Without_Variables(string serviceId)
    {
        string profileKey = ExpectedNames(serviceId).ProfileKey;
        ClientConfig config = CreateConfig(serviceId, $"services = svc\n[services svc]\n{profileKey} =\n  endpoint_url = http://profile-service-host:4566");

        Assert.Equal("http://profile-service-host:4566/", Resolve(config));
    }

    [Theory, MemberData(nameof(Services))]
    public void Profile_Global_Endpoint_Should_Apply_Without_Variables(string serviceId)
    {

        Assert.Equal("http://profile-global-host:4566/", Resolve(CreateConfig(serviceId, "endpoint_url = http://profile-global-host:4566")));
    }

    [Theory, MemberData(nameof(Services))]
    public void Profile_Service_Endpoint_Should_Win_Over_The_Profile_Global_Endpoint(string serviceId)
    {
        string profileKey = ExpectedNames(serviceId).ProfileKey;
        ClientConfig config = CreateConfig(serviceId,
            $"endpoint_url = http://profile-global-host:4566\nservices = svc\n[services svc]\n{profileKey} =\n  endpoint_url = http://profile-service-host:4566");

        Assert.Equal("http://profile-service-host:4566/", Resolve(config));
    }

    [Theory, MemberData(nameof(Services))]
    public void Variables_Should_Win_Over_The_Profile(string serviceId)
    {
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
        string profileKey = ExpectedNames(serviceId).ProfileKey;
        ClientConfig config = CreateConfig(serviceId,
            $"ignore_configured_endpoint_urls = true\nendpoint_url = http://profile-global-host:4566\nservices = svc\n[services svc]\n{profileKey} =\n  endpoint_url = http://profile-service-host:4566");

        Assert.Null(Resolve(config));
    }

    [Theory, MemberData(nameof(Services))]
    public void Profile_Ignore_Setting_Should_Not_Turn_Off_The_Variables(string serviceId)
    {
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
        string profileKey = ExpectedNames(serviceId).ProfileKey;
        // The same contract through a profile, which every platform can express. See the comment on the variable case.
        ClientConfig config = CreateConfig(serviceId, $"services = svc\n[services svc]\n{profileKey} =\n  endpoint_url =");

        Assert.Equal(string.Empty, Resolve(config));
    }

    // Written out independently of the SDK: its prefix, upper or lower case, and spaces turned into '_'.
    private static (string Variable, string ProfileKey) ExpectedNames(string serviceId) =>
        string.Equals(serviceId, "S3", StringComparison.Ordinal) ? (S3Variable, "s3") : (IotDataVariable, "iot_data_plane");

    private static string OtherService(string serviceId) => string.Equals(serviceId, "S3", StringComparison.Ordinal) ? "IoT Data Plane" : "S3";

    // The library sets the region before its first ServiceURL read; the read runs the SDK's lazy resolution once.
    private static string? Resolve(ClientConfig config)
    {
        config.RegionEndpoint = RegionEndpoint.EUCentral1;
        return config.ServiceURL;
    }

    private ClientConfig CreateConfig(string serviceId, string profileBody = "", bool pinIgnoreToFalse = true)
    {
        ClientConfig config = string.Equals(serviceId, "S3", StringComparison.Ordinal) ? new AmazonS3Config() : new AmazonIotDataConfig();
        config.Profile = WriteProfile(profileBody);
        if (pinIgnoreToFalse)
        {
            config.IgnoreConfiguredEndpointUrls = false;
        }

        return config;
    }

    private Profile WriteProfile(string body)
    {
        // The SDK treats the profile location as a credentials file and reads profile settings from the sibling config file.
        string directory = Path.Combine(_profileDirectory, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string credentials = Path.Combine(directory, "credentials");
        File.WriteAllText(credentials, string.Empty);
        File.WriteAllText(Path.Combine(directory, "config"), "[profile contract]\n" + body + "\n");

        return new Profile("contract", credentials);
    }
}
