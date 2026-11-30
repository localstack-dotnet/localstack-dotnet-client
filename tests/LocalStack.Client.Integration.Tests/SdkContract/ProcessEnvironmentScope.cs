using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Amazon.Runtime.CredentialManagement;
using Amazon.Runtime.Internal;

[assembly: AssemblyFixture(typeof(LocalStack.Client.Integration.Tests.SdkContract.ProcessEnvironmentScope))]

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>
/// The assembly fixture pins the SDK's shared profile defaults to empty temporary files and keeps ordinary client
/// construction tests on the configured emulator. The endpoint scopes clear ambient settings and restore them on disposal.
/// </summary>
internal sealed class ProcessEnvironmentScope : IDisposable
{
    private const string ConfigFileVariable = "AWS_CONFIG_FILE";
    private const string CredentialsFileVariable = "AWS_SHARED_CREDENTIALS_FILE";
    private const string IgnoreEndpointVariables = "AWS_IGNORE_CONFIGURED_ENDPOINT_URLS";

    private static readonly string[] ScopedVariables =
    [
        ConfigFileVariable, CredentialsFileVariable, "AWS_PROFILE", "AWS_REGION", "AWS_DEFAULT_REGION",
        "AWS_ENDPOINT_URL", "AWS_ENDPOINT_URL_S3", "AWS_ENDPOINT_URL_IOT_DATA_PLANE",
        IgnoreEndpointVariables, "AWS_USE_FIPS_ENDPOINT", "AWS_USE_DUALSTACK_ENDPOINT",
    ];

    private readonly Dictionary<string, string?> _saved = new(StringComparer.Ordinal);
    private readonly string? _defaultProfileDirectory;

    public ProcessEnvironmentScope()
    {
        _defaultProfileDirectory = Path.Combine(Path.GetTempPath(), "localstack-test-default-profiles-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_defaultProfileDirectory);
        try
        {
            string config = Path.Combine(_defaultProfileDirectory, "config");
            string credentials = Path.Combine(_defaultProfileDirectory, "credentials");
            File.WriteAllText(config, string.Empty);
            File.WriteAllText(credentials, string.Empty);

            // SharedCredentialsFile caches both default paths for the process. Pin them before any test uses the SDK.
            // With AWS_CONFIG_FILE cleared later, the SDK still reads a per-test profile's sibling config file.
            SaveAndSet(ConfigFileVariable, config);
            SaveAndSet(CredentialsFileVariable, credentials);
            RuntimeHelpers.RunClassConstructor(typeof(SharedCredentialsFile).TypeHandle);
        }
        catch
        {
            Directory.Delete(_defaultProfileDirectory, recursive: true);
            throw;
        }
        finally
        {
            RestoreVariables();
            _saved.Clear();
        }

        // Ordinary creation tests assert the configured emulator. The endpoint test scopes clear this SDK switch.
        SaveAndSet(IgnoreEndpointVariables, "true");
    }

    internal ProcessEnvironmentScope(IEnumerable<string> variables)
    {
        try
        {
            foreach (string variable in variables)
            {
                SaveAndSet(variable, null);
            }

            SaveAndSet("AWS_EC2_METADATA_DISABLED", "true");
            ResetSdkCaches();
        }
        catch
        {
            RestoreVariables();
            throw;
        }
    }

    internal static ProcessEnvironmentScope ForEndpointTests() =>
        new(EndpointTestVariables().Distinct(Path.DirectorySeparatorChar == '\\' ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal));

    private static IEnumerable<string> EndpointTestVariables()
    {
        foreach (string variable in ScopedVariables)
        {
            yield return variable;
        }

        foreach (string variable in Environment.GetEnvironmentVariables().Keys)
        {
            if (variable.StartsWith("AWS_ENDPOINT_URL", StringComparison.OrdinalIgnoreCase))
            {
                yield return variable;
            }
        }
    }

    private void SaveAndSet(string variable, string? value)
    {
        _saved.Add(variable, Environment.GetEnvironmentVariable(variable));
        Environment.SetEnvironmentVariable(variable, value);
    }

    private void RestoreVariables()
    {
        foreach (KeyValuePair<string, string?> saved in _saved)
        {
            Environment.SetEnvironmentVariable(saved.Key, saved.Value);
        }
    }

    internal static void ResetSdkCaches()
    {
        FallbackRegionFactory.Reset();
        FallbackInternalConfigurationFactory.Reset();
    }

    public void Dispose()
    {
        RestoreVariables();
        if (_defaultProfileDirectory is { } directory)
        {
            Directory.Delete(directory, recursive: true);
            return;
        }

        ResetSdkCaches();
    }
}
