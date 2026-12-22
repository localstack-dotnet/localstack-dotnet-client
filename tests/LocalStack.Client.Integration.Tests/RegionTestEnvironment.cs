using System.IO;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// The process environment of an offline endpoint or region case: environment settings that can choose an endpoint or a region
/// are cleared and restored; the SDK's default shared profile files
/// are empty temporary files; the EC2 instance metadata endpoint is off; the culture is invariant; and the SDK's region
/// caches are reset on every change.
/// </summary>
/// <remarks>
/// <para>
/// The temporary profile files are selected through <see cref="AWSConfigs.AWSProfilesLocation" />, with <c>AWS_CONFIG_FILE</c>
/// cleared so that the SDK reads the <c>config</c> file beside them. <see cref="ProcessEnvironmentScope" /> pins both
/// cached defaults to empty files before the tests start, so restoring the variables cannot select the user's files.
/// </para>
/// <para>
/// The scope also turns off and restores two region sources no variable redirects: <see cref="AWSConfigs.AWSRegion" />, and
/// on Windows the encrypted .NET SDK credential store, which <see cref="AWSConfigs.DisableLegacyPersistenceStore" /> skips.
/// Users run in <see cref="ProcessEnvironmentCollectionDefinition" />, which never runs in parallel.
/// </para>
/// </remarks>
internal sealed class RegionTestEnvironment : IDisposable
{
    /// <summary>The temporary directories come first, so a failure there cannot leave the variables cleared.</summary>
    private readonly TemporaryProfiles _profiles = new();
    private readonly string _emptyFiles = Path.Combine(Path.GetTempPath(), "localstack-region-env-" + Guid.NewGuid().ToString("N"));
    private readonly ProcessEnvironmentScope _environment = ProcessEnvironmentScope.ForEndpointTests();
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
        ProcessEnvironmentScope.ResetSdkCaches();
    }

    /// <summary>Gives the default profile of the temporary shared config file a region, as a developer's own profile might.</summary>
    public void SetDefaultProfileRegion(string region) => SetDefaultProfile($"region = {region}");

    /// <summary>Replaces the default profile of the temporary shared config file with <paramref name="body" />.</summary>
    public void SetDefaultProfile(string body)
    {
        File.WriteAllText(ConfigFile, $"[default]\n{body}\n");
        ProcessEnvironmentScope.ResetSdkCaches();
    }

    /// <summary>A profile with an empty body, for a client configuration that must not read the user's profiles.</summary>
    public Profile EmptyProfile() => _profiles.Write(string.Empty);

    /// <summary>Static: the variables are process-wide; callers hold an instance so that the scope restores them.</summary>
    public static void SetAmbientRegion(string? region) => Set("AWS_REGION", region);

    public static void Set(string variable, string? value)
    {
        Environment.SetEnvironmentVariable(variable, value);
        ProcessEnvironmentScope.ResetSdkCaches();
    }

    public void Dispose()
    {
        _culture.Dispose();
        AWSConfigs.DisableLegacyPersistenceStore = _disableLegacyPersistenceStore;
        AWSConfigs.AWSRegion = _awsRegion;
        AWSConfigs.AWSProfilesLocation = _profilesLocation;
        _environment.Dispose();
        _profiles.Dispose();
        Directory.Delete(_emptyFiles, recursive: true);
    }

    private string ConfigFile => Path.Combine(_emptyFiles, "config");

    private string CredentialsFile => Path.Combine(_emptyFiles, "credentials");
}
