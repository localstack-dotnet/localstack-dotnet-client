using System.Threading;

namespace LocalStack.Build.SourceRules;

/// <summary>Refuses the ways to silence an analyzer outside <c>.editorconfig</c>, the one place for it.</summary>
internal static partial class SuppressionRule
{
    /// <summary>The attributes by name, so that a second line or an alias does not hide them.</summary>
    [GeneratedRegex(@"^#\s*(pragma\s+warning|nullable\s+disable)\b|\b(Unconditional)?SuppressMessage(Attribute)?\b|\bGeneratedCode(Attribute)?\b", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: Timeout.Infinite)]
    private static partial Regex InCode { get; }

    // Keeps a limit: each tag without its '>' is searched to the end of the line, so the time grows with the square of their number.
    [GeneratedRegex(@"<(NoWarn|WarningsNotAsErrors|MSBuildWarningsAsMessages|CodeAnalysisRuleSet|GlobalAnalyzerConfigFiles|EditorConfigFiles)\b|<(Analyzer|PackageReference)\s+Remove\b|<(TreatWarningsAsErrors|MSBuildTreatWarningsAsErrors|CodeAnalysisTreatWarningsAsErrors|RunAnalyzers|RunAnalyzersDuringBuild|EnableNETAnalyzers|EnforceCodeStyleInBuild|GenerateDocumentationFile|EnablePackageValidation)\b[^>]*>\s*false\b|<AnalysisMode\w*\b[^>]*>(?!\s*All\b)|<Nullable\b[^>]*>(?!\s*enable\b)", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex InProject { get; }

    // Keeps a limit: each quote that is never closed is searched to the end of the line, so the time grows with the square of their number.
    [GeneratedRegex("\"(\\\\.|[^\"\\\\])*\"", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Text { get; }

    /// <summary>Returns a line for each suppression in a C# file or a file of MSBuild.</summary>
    internal static IEnumerable<string> Find(string path, string text)
    {
        var isCode = path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase);
        string[] lines = [.. text.Split('\n').Select(line => line.Trim())];
        // Only above the first code does the compiler take a file for generated.
        var head = lines.TakeWhile(line => line.Length == 0 || IsComment(line)).Count();

        return lines.Select((line, index) => (Line: line, Number: index + 1))
                    .Where(entry => isCode ? SilencesInCode(entry.Line, isHead: entry.Number <= head) : InProject.IsMatch(entry.Line))
                    .Select(entry => $"{path}:{entry.Number}: '{entry.Line}' silences a rule. The only place for an exception is .editorconfig, with its winner.");
    }

    private static bool SilencesInCode(string line, bool isHead) =>
        IsComment(line)
            ? line.Contains("jscpd:ignore", StringComparison.OrdinalIgnoreCase) || (isHead && line.Contains("<auto", StringComparison.OrdinalIgnoreCase))
            : InCode.IsMatch(Text.Replace(line, string.Empty));

    private static bool IsComment(string line) => line is ['/', '/' or '*', ..] or ['*', ..];
}
