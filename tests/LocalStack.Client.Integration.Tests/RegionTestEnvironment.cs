using System.IO;
using Amazon.Runtime.Internal;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// The process environment of an offline endpoint or region case: every variable that can choose an S3, SNS or IoT Data
/// endpoint, or a region, is saved, cleared and restored without reading its value; the SDK's default shared profile files
/// are empty temporary files; the EC2 instance metadata endpoint is off; the culture is invariant; and the SDK's region
/// caches are reset on every change.
/// </summary>
/// <remarks>
/// <para>
/// The temporary profile files are selected through <see cref="AWSConfigs.AWSProfilesLocation" />, with <c>AWS_CONFIG_FILE</c>
/// cleared so that the SDK reads the <c>config</c> file beside them. The two variables cannot do it: the SDK's
/// <c>SharedCredentialsFile</c> reads them once per process, in its static constructor, and a set <c>AWS_CONFIG_FILE</c> then
/// makes every later read use that first path, which is the user's own <c>~/.aws/config</c> when anything touched profiles
/// before the first scope.
/// </para>
/// <para>
/// The scope also turns off and restores two region sources no variable redirects: <see cref="AWSConfigs.AWSRegion" />, and
/// on Windows the encrypted .NET SDK credential store, which <see cref="AWSConfigs.DisableLegacyPersistenceStore" /> skips.
/// Users run in <see cref="ProcessEnvironmentCollectionDefinition" />, which never runs in parallel.
/// </para>
/// </remarks>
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
    private readonly bool _disableLegacyPersistenceStore = AWSConfigs.DisableLegacyPersistenceStore;
    private readonly string? _awsRegion = AWSConfigs.AWSRegion;
    private readonly string? _profilesLocation = AWSConfigs.AWSProfilesLocation;

    public RegionTestEnvironment()
    {
        AWSConfigs.DisableLegacyPersistenceStore = true;
        AWSConfigs.AWSRegion = null;
        // The SDK's region fallback reads the default profile; empty files keep the user's own region out of every case.
        Directory.CreateDirectory(_emptyFiles);
        File.WriteAllText(ConfigFile, string.Empty);
        File.WriteAllText(CredentialsFile, string.Empty);
        AWSConfigs.AWSProfilesLocation = CredentialsFile;
        // Without a region, the SDK's fallback would otherwise ask the EC2 instance metadata endpoint.
        Set("AWS_EC2_METADATA_DISABLED", "true");
    }

    /// <summary>Gives the default profile of the temporary shared config file a region, as a developer's own profile might.</summary>
    public void SetDefaultProfileRegion(string region) => SetDefaultProfile($"region = {region}");

    /// <summary>Replaces the default profile of the temporary shared config file with <paramref name="body" />.</summary>
    public void SetDefaultProfile(string body)
    {
        File.WriteAllText(ConfigFile, $"[default]\n{body}\n");
        ResetSdkCaches();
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
        AWSConfigs.DisableLegacyPersistenceStore = _disableLegacyPersistenceStore;
        AWSConfigs.AWSRegion = _awsRegion;
        AWSConfigs.AWSProfilesLocation = _profilesLocation;
        ResetSdkCaches();
        _profiles.Dispose();
        Directory.Delete(_emptyFiles, recursive: true);
    }

    private string ConfigFile => Path.Combine(_emptyFiles, "config");

    private string CredentialsFile => Path.Combine(_emptyFiles, "credentials");

    private static void ResetSdkCaches()
    {
        FallbackRegionFactory.Reset();
        FallbackInternalConfigurationFactory.Reset();
    }
}
