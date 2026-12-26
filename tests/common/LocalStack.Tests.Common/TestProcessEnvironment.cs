using System.IO;
using System.Runtime.CompilerServices;
using Amazon;
using Amazon.Runtime.CredentialManagement;

namespace LocalStack.Tests.Common;

/// <summary>
/// The assembly fixture that keeps a test process away from the developer's AWS account: no variable, no profile file, no
/// credential store of the SDK on Windows, and no request that leaves the machine.
/// </summary>
internal sealed class TestProcessEnvironment : IDisposable
{
    private const string ConfigFileVariable = "AWS_CONFIG_FILE";
    private const string CredentialsFileVariable = "AWS_SHARED_CREDENTIALS_FILE";

    private readonly string _profiles = Path.Combine(Path.GetTempPath(), "localstack-test-default-profiles-" + Guid.NewGuid().ToString("N"));
    private readonly ProcessEnvironmentScope _variables = new();

    public TestProcessEnvironment()
    {
        try
        {
            PinProfileDefaults();
            // Ordinary creation tests assert the configured emulator. The endpoint test scopes clear this SDK switch.
            Environment.SetEnvironmentVariable("AWS_IGNORE_CONFIGURED_ENDPOINT_URLS", "true");
            AWSConfigs.DisableLegacyPersistenceStore = true;
            EmulatorEgressGuard.Install();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _variables.Dispose();
        Directory.Delete(_profiles, recursive: true);
    }

    /// <summary>
    /// SharedCredentialsFile caches both default paths for the process, so they are set before any test uses the SDK. They are
    /// cleared again, because with AWS_CONFIG_FILE set the SDK would not read the config file beside a profile of a single test.
    /// </summary>
    private void PinProfileDefaults()
    {
        Directory.CreateDirectory(_profiles);
        var config = Path.Combine(_profiles, "config");
        var credentials = Path.Combine(_profiles, "credentials");
        File.WriteAllText(config, string.Empty);
        File.WriteAllText(credentials, string.Empty);

        Environment.SetEnvironmentVariable(ConfigFileVariable, config);
        Environment.SetEnvironmentVariable(CredentialsFileVariable, credentials);
        RuntimeHelpers.RunClassConstructor(typeof(SharedCredentialsFile).TypeHandle);
        Environment.SetEnvironmentVariable(ConfigFileVariable, null);
        Environment.SetEnvironmentVariable(CredentialsFileVariable, null);
    }
}
