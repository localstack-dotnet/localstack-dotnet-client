using System.Globalization;
using Microsoft.CodeAnalysis;

namespace LocalStack.Build.RepositoryChecks;

/// <summary>A file that this Roslyn cannot parse would lose tests without a word.</summary>
internal static class UnreadableFilesCheck
{
    internal static IEnumerable<Finding> Find(IReadOnlyList<SourceFile> files) => files.SelectMany(FindIn).Distinct();

    private static IEnumerable<Finding> FindIn(SourceFile file) =>
        from error in TargetReading.All.SelectMany(reading => file.Parse(reading).GetDiagnostics())
        where error.Severity == DiagnosticSeverity.Error
        select new Finding(file.Path, error.Location.GetLineSpan().StartLinePosition.Line + 1,
            $"Parse: {error.GetMessage(CultureInfo.InvariantCulture)} Fix the code, or update Microsoft.CodeAnalysis.CSharp when the SDK accepts it.");
}
