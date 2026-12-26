namespace LocalStack.Build.SourceRules;

/// <summary>Refuses a C# file that is longer than a reader can hold.</summary>
internal static class FileSizeRule
{
    private const int Limit = 800;

    /// <summary>Published tests, which stay in one piece. Each may only get shorter.</summary>
    private static readonly Dictionary<string, int> Longer = new(StringComparer.Ordinal)
    {
        ["tests/LocalStack.Client.Generators.Tests/GeneratorTests.cs"] = 917,
        ["tests/LocalStack.Client.Integration.Tests/CreateClientByImplementationTests.cs"] = 1230,
        ["tests/LocalStack.Client.Integration.Tests/CreateClientByInterfaceTests.cs"] = 1268,
    };

    /// <summary>Returns a line when the file is longer than it may be.</summary>
    internal static IEnumerable<string> Find(string path, string text)
    {
        var lines = text.Split('\n').Length - (text.EndsWith('\n') ? 1 : 0);
        var limit = Longer.GetValueOrDefault(path, Limit);

        if (lines > limit)
        {
            yield return $"{path}: {lines} lines, and it may have {limit}. Split it by subject.";
        }
    }
}
