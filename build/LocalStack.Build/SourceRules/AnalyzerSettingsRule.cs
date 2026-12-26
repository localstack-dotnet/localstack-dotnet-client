namespace LocalStack.Build.SourceRules;

/// <summary>Keeps the settings of the analyzers readable: each section once, each path alive, and a winner for each rule that is lowered.</summary>
internal static partial class AnalyzerSettingsRule
{
    /// <summary>The section that gives each rule its level. What it lowers is a choice for the whole repository and needs no winner.</summary>
    private const string Levels = "*.cs";

    [GeneratedRegex(@"^\[(?<glob>.+)\]$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Section { get; }

    [GeneratedRegex(@"(?:\.severity\s*=|:)\s*(?:none|silent|refactoring|suggestion)\b|^generated_code\s*=\s*true\b", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Lowers { get; }

    [GeneratedRegex(@"(?:\.severity\s*=|:)\s*default\b", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex HidesItsLevel { get; }

    /// <summary>Returns a line for each section that stands twice or names no file, and for each entry that lowers a rule in silence.</summary>
    /// <param name="path">The path of the settings file.</param>
    /// <param name="text">Its text.</param>
    /// <param name="matchesFile">Says whether a file of the repository matches a glob without alternatives.</param>
    internal static IEnumerable<string> Find(string path, string text, Func<string, bool> matchesFile)
    {
        var lines = text.Split('\n').Select(line => line.Trim()).ToArray();
        var first = new Dictionary<string, int>(StringComparer.Ordinal);
        var glob = string.Empty;
        var comment = string.Empty;
        var reasonOfSection = string.Empty;

        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            var place = $"{path}:{index + 1}: {line}";

            if (line.StartsWith('#'))
            {
                var continues = index > 0 && lines[index - 1].StartsWith('#');
                comment = continues ? $"{comment} {line}" : line;
            }
            else if (Section.Match(line) is { Success: true } section)
            {
                glob = section.Groups["glob"].Value;
                // A section without a comment of its own belongs to the one above it.
                reasonOfSection = comment;

                foreach (var problem in CheckSection(glob, index + 1, first, matchesFile))
                {
                    yield return $"{place} {problem}";
                }
            }
            else if (HidesItsLevel.IsMatch(line))
            {
                yield return $"{place} hides which level it gives. Write the level.";
            }
            else if (Lowers.IsMatch(line) && !string.Equals(glob, Levels, StringComparison.Ordinal) && !NamesWinner(comment) && !NamesWinner(reasonOfSection))
            {
                yield return $"{place} lowers a rule and does not say who wins. Write the reason and 'Winner: ...' above it.";
            }
        }
    }

    private static IEnumerable<string> CheckSection(string glob, int number, Dictionary<string, int> first, Func<string, bool> matchesFile)
    {
        if (!first.TryAdd(glob, number))
        {
            yield return $"stands in line {first[glob]} already.";
        }

        // A glob without a folder names a kind of file, which may have no example today.
        foreach (var dead in Alternatives(glob).Where(alternative => alternative.Contains('/', StringComparison.Ordinal) && !matchesFile(alternative)))
        {
            yield return $"names {dead}, and no file is there.";
        }
    }

    private static bool NamesWinner(string comment) => comment.Contains("winner", StringComparison.OrdinalIgnoreCase);

    /// <summary>Writes a glob with groups such as <c>{a,b}</c> as one glob for each choice.</summary>
    private static IEnumerable<string> Alternatives(string glob)
    {
        var close = glob.IndexOf('}', StringComparison.Ordinal);

        if (close < 0)
        {
            return [glob];
        }

        // The innermost group: from the first closing brace back to the brace that opened it.
        var open = glob.LastIndexOf('{', close);

        return glob[(open + 1)..close].Split(',').SelectMany(choice => Alternatives($"{glob[..open]}{choice}{glob[(close + 1)..]}"));
    }
}
