using System.Threading;

namespace LocalStack.Build.SourceRules;

/// <summary>Keeps the settings of the analyzers readable: each section once, each path alive, and a winner for each rule that is lowered.</summary>
internal static partial class AnalyzerSettingsRule
{
    /// <summary>The section that gives each rule its level. What it lowers is a choice for the whole repository and needs no winner.</summary>
    private const string Levels = "*.cs";

    [GeneratedRegex(@"^\[(?<glob>.+)\]$", RegexOptions.None, matchTimeoutMilliseconds: Timeout.Infinite)]
    private static partial Regex Section { get; }

    [GeneratedRegex(@"(?:\.severity\s*=|:)\s*(?:none|silent|refactoring|suggestion)\b|^generated_code\s*=\s*true\b", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: Timeout.Infinite)]
    private static partial Regex Lowers { get; }

    [GeneratedRegex(@"(?:\.severity\s*=|:)\s*default\b", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: Timeout.Infinite)]
    private static partial Regex HidesItsLevel { get; }

    /// <summary>Returns a line for each section that stands twice or names no file, and for each entry that lowers a rule in silence.</summary>
    /// <param name="path">The path of the settings file.</param>
    /// <param name="text">Its text.</param>
    /// <param name="matchesFile">Says whether a file of the repository matches a glob without alternatives.</param>
    internal static IEnumerable<string> Find(string path, string text, Func<string, bool> matchesFile)
    {
        var sections = new HashSet<string>(StringComparer.Ordinal);
        var (glob, reason, comment) = (string.Empty, string.Empty, string.Empty);

        foreach (var (index, line) in text.Split('\n').Select(line => line.Trim()).Index())
        {
            // A reason counts only for what stands directly below it.
            comment = line switch { [] => string.Empty, ['#', ..] => $"{comment} {line}", _ => comment };
            var problems = Enumerable.Empty<string>();

            if (Section.Match(line) is { Success: true } section)
            {
                (glob, reason, comment) = (section.Groups["glob"].Value, comment, string.Empty);
                problems = CheckSection(glob, isNew: sections.Add(glob), matchesFile);
            }
            else if (!line.StartsWith('#'))
            {
                problems = CheckEntry(line, needsWinner: !string.Equals(glob, Levels, StringComparison.Ordinal), reason + comment);
            }

            foreach (var problem in problems)
            {
                yield return $"{path}:{index + 1}: {line} {problem}";
            }
        }
    }

    private static IEnumerable<string> CheckSection(string glob, bool isNew, Func<string, bool> matchesFile)
    {
        // A glob without a folder names a kind of file, which may have no example today.
        var dead = Alternatives(glob).Where(alternative => alternative.Contains('/', StringComparison.Ordinal) && !matchesFile(alternative));

        return [.. dead.Select(file => $"names {file}, and no file is there."), .. isNew ? Enumerable.Empty<string>() : ["stands twice."]];
    }

    private static IEnumerable<string> CheckEntry(string entry, bool needsWinner, string reason)
    {
        if (HidesItsLevel.IsMatch(entry))
        {
            yield return "hides which level it gives. Write the level.";
        }
        else if (needsWinner && Lowers.IsMatch(entry) && !reason.Contains("winner", StringComparison.OrdinalIgnoreCase))
        {
            yield return "lowers a rule and does not say who wins. Write the reason and 'Winner: ...' above it.";
        }
    }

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
