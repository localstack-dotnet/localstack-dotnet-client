using System.Collections.Generic;
using Amazon.Runtime.Internal;

namespace LocalStack.Client.Tests.SessionTests;

/// <summary>
/// Clears every process variable that can move an endpoint or a region, restores each on dispose without reading its value
/// out, and turns the EC2 instance metadata endpoint off. With <c>AWS_CONFIG_FILE</c> cleared the SDK reads the
/// <c>config</c> file beside a <see cref="ClientConfig.Profile" /> location, which is what the profile cases write; a set
/// variable would make it read that file instead, or the path it cached at its first profile access.
/// </summary>
/// <remarks>Users run in <see cref="ProcessEnvironmentCollectionDefinition" />, which never runs in parallel.</remarks>
internal sealed class AwsEnvironmentScope : IDisposable
{
    private static readonly string[] Variables =
    [
        "AWS_CONFIG_FILE", "AWS_SHARED_CREDENTIALS_FILE", "AWS_PROFILE", "AWS_REGION", "AWS_DEFAULT_REGION", "AWS_ENDPOINT_URL", "AWS_ENDPOINT_URL_S3",
        "AWS_ENDPOINT_URL_SNS", "AWS_IGNORE_CONFIGURED_ENDPOINT_URLS", "AWS_USE_FIPS_ENDPOINT", "AWS_USE_DUALSTACK_ENDPOINT", "AWS_EC2_METADATA_DISABLED",
    ];

    private readonly Dictionary<string, string?> _saved = new(StringComparer.Ordinal);

    public AwsEnvironmentScope()
    {
        foreach (string variable in Variables)
        {
            _saved[variable] = Environment.GetEnvironmentVariable(variable);
            Environment.SetEnvironmentVariable(variable, null);
        }

        Environment.SetEnvironmentVariable("AWS_EC2_METADATA_DISABLED", "true");
        ResetSdkCaches();
    }

    public void Dispose()
    {
        foreach (KeyValuePair<string, string?> saved in _saved)
        {
            Environment.SetEnvironmentVariable(saved.Key, saved.Value);
        }

        ResetSdkCaches();
    }

    private static void ResetSdkCaches()
    {
        FallbackRegionFactory.Reset();
        FallbackInternalConfigurationFactory.Reset();
    }
}
