using System.Collections.Generic;
using Amazon.Runtime.Internal;

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>
/// Saves and clears process environment variables, and restores them on dispose without reading their values out.
/// </summary>
/// <remarks>
/// Dispose also resets the AWS SDK's process-wide <see cref="FallbackInternalConfigurationFactory" /> cache, which a test may
/// have refreshed while a variable was set, so later tests see the restored environment.
/// </remarks>
internal sealed class ProcessEnvironmentScope : IDisposable
{
    private readonly Dictionary<string, string?> _saved = new(StringComparer.Ordinal);

    public ProcessEnvironmentScope(IEnumerable<string> variables)
    {
        try
        {
            foreach (string variable in variables)
            {
                _saved[variable] = Environment.GetEnvironmentVariable(variable);
                Environment.SetEnvironmentVariable(variable, null);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        foreach (KeyValuePair<string, string?> saved in _saved)
        {
            Environment.SetEnvironmentVariable(saved.Key, saved.Value);
        }

        FallbackInternalConfigurationFactory.Reset();
    }
}
