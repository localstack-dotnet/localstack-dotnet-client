using System.Linq;

namespace LocalStack.Tests.Common;

/// <summary>
/// Takes every variable that begins with <c>AWS_</c> out of the process, and puts the developer's own back at the end. The
/// prefix covers the names that a later version of the SDK brings. No value is ever printed.
/// </summary>
internal sealed class ProcessEnvironmentScope : IDisposable
{
    private readonly Dictionary<string, string?> _saved = ReadVariables();

    public ProcessEnvironmentScope()
    {
        Clear();
        Environment.SetEnvironmentVariable("AWS_EC2_METADATA_DISABLED", "true");
    }

    /// <summary>A scope for tests that set such variables themselves. Theirs go at the end too.</summary>
    public static ProcessEnvironmentScope ForEndpointTests()
    {
        var scope = new ProcessEnvironmentScope();
        ResetSdkCaches();

        return scope;
    }

    public static void ResetSdkCaches()
    {
        FallbackRegionFactory.Reset();
        FallbackInternalConfigurationFactory.Reset();
    }

    public void Dispose()
    {
        Clear();

        foreach (KeyValuePair<string, string?> saved in _saved)
        {
            Environment.SetEnvironmentVariable(saved.Key, saved.Value);
        }

        ResetSdkCaches();
    }

    private static Dictionary<string, string?> ReadVariables() =>
        Environment.GetEnvironmentVariables().Keys.Cast<string>()
                   .Where(variable => variable.StartsWith("AWS_", StringComparison.OrdinalIgnoreCase))
                   .ToDictionary(variable => variable, Environment.GetEnvironmentVariable, StringComparer.Ordinal);

    private static void Clear()
    {
        foreach (string variable in ReadVariables().Keys)
        {
            Environment.SetEnvironmentVariable(variable, null);
        }
    }
}
