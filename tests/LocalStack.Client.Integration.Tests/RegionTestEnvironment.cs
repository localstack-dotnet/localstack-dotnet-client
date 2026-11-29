using System.IO;
using Amazon.Runtime.Internal;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// The process environment of an offline endpoint or region case: every variable that can choose an S3, SNS or IoT Data
/// endpoint, or a region, is saved, cleared
/// and restored without reading its value, the shared config and credentials files are empty temporary files, the EC2
/// instance metadata endpoint is off, the culture is invariant, and the SDK's region caches are reset on every change.
/// </summary>
/// <remarks>Users run in <see cref="ProcessEnvironmentCollectionDefinition" />, which never runs in parallel.</remarks>
internal sealed class RegionTestEnvironment : IDisposable
{
    private static readonly string[] TouchedVariables =
    [
        "AWS_ENDPOINT_URL", "AWS_ENDPOINT_URL_S3", "AWS_ENDPOINT_URL_SNS", "AWS_ENDPOINT_URL_IOT_DATA_PLANE", "AWS_IGNORE_CONFIGURED_ENDPOINT_URLS", "AWS_REGION", "AWS_DEFAULT_REGION", "AWS_PROFILE",
        "AWS_CONFIG_FILE", "AWS_SHARED_CREDENTIALS_FILE", "AWS_EC2_METADATA_DISABLED",
    ];

    // The temporary directories come first, so a failure there cannot leave the variables cleared.
    private readonly TemporaryProfiles _profiles = new();
    private readonly string _emptyFiles = Path.Combine(Path.GetTempPath(), "localstack-region-env-" + Guid.NewGuid().ToString("N"));
    private readonly ProcessEnvironmentScope _environment = new(TouchedVariables);
    private readonly CultureScope _culture = new();

    public RegionTestEnvironment()
    {
        // The SDK's region fallback reads the shared files; empty ones keep the user's own region out of every case.
        Directory.CreateDirectory(_emptyFiles);
        File.WriteAllText(Path.Combine(_emptyFiles, "config"), string.Empty);
        File.WriteAllText(Path.Combine(_emptyFiles, "credentials"), string.Empty);
        Set("AWS_CONFIG_FILE", Path.Combine(_emptyFiles, "config"));
        Set("AWS_SHARED_CREDENTIALS_FILE", Path.Combine(_emptyFiles, "credentials"));
        // Without a region, the SDK's fallback would otherwise ask the EC2 instance metadata endpoint.
        Set("AWS_EC2_METADATA_DISABLED", "true");
    }

    /// <summary>A profile with an empty body, for a client configuration that must not read the user's profiles.</summary>
    public Profile EmptyProfile() => _profiles.Write(string.Empty);

    // Static: the variables are process-wide; callers hold an instance so that the scope restores them.
    public static void SetAmbientRegion(string? region) => Set("AWS_REGION", region);

    public static void Set(string variable, string? value)
    {
        Environment.SetEnvironmentVariable(variable, value);
        ResetSdkCaches();
    }

    public void Dispose()
    {
        _culture.Dispose();
        _environment.Dispose();
        ResetSdkCaches();
        _profiles.Dispose();
        Directory.Delete(_emptyFiles, recursive: true);
    }

    private static void ResetSdkCaches()
    {
        FallbackRegionFactory.Reset();
        FallbackInternalConfigurationFactory.Reset();
    }
}
