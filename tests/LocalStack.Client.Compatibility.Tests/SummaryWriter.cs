using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>Writes the comparison as a Markdown table, one line per behavior-table row, for the pull request description.</summary>
internal static class SummaryWriter
{
    private const int MaxValueLength = 90;

    /// <summary>One sentence for a reader who opens neither the table nor the log. The canary puts it on its run page.</summary>
    private static string Verdict(HarnessRun v30, HarnessRun v31, IReadOnlyList<RowResult> rows)
    {
        if (!string.Equals(Packages(v30), Packages(v31), StringComparison.Ordinal))
        {
            return $"The two harnesses ran with different AWS SDK versions, so the comparison with 3.0 says nothing: {Packages(v30)} for 3.0, {Packages(v31)} for this source.";
        }

        RowResult[] failing = [.. rows.Where(row => row.Failures.Count > 0)];

        return failing.Length == 0
            ? $"With {Packages(v31)}, this source differs from 3.0 only as the endpoint behavior table says."
            : Line("With {0}, this source differs from 3.0 in a way that the endpoint behavior table does not list, in row(s) {1}; the first of {2} difference(s): {3}",
                   Packages(v31), string.Join(", ", failing.Select(row => row.Row)), failing.Sum(row => row.Failures.Count), // GitHub drops <none> and <absent> as unknown tags.
                   string.Join("&lt;", Cell(failing[0].Failures[0]).Split('<')));
    }

    private static string Packages(HarnessRun run)
    {
        string s3 = run.Versions["awsSdkServices"].Split(';').Single(entry => entry.StartsWith("AWSSDK.S3=", StringComparison.Ordinal)).Remove(0, "AWSSDK.S3=".Length);

        return $"AWSSDK.Core {run.Versions["awsSdkCore"]}, Setup {run.Versions["awsSdkSetup"]} and S3 {s3}";
    }

    public static string Write(HarnessRun v30, HarnessRun v31, IReadOnlyList<RowResult> rows)
    {
        var text = new StringBuilder();
        text.AppendLine("# 3.0 to 3.1 differential compatibility")
            .AppendLine()
            // The canary workflow reads this third line.
            .AppendLine(Verdict(v30, v31, rows))
            .AppendLine()
            .AppendLine(Line("- LocalStack.Client: `{0}` against `{1}`", v30.Versions["localStackClient"], v31.Versions["localStackClient"]))
            .AppendLine(Line("- AWSSDK.Core `{0}`, Setup `{1}`; runtime `{2}` (`{3}`)",
                             v31.Versions["awsSdkCore"], v31.Versions["awsSdkSetup"], v31.Versions["framework"], v31.Versions["targetFramework"]))
            .AppendLine(Line("- Scenarios: {0} per harness; rows: {1}; failing rows: {2}", v30.Scenarios.Count, rows.Count, rows.Count(row => row.Failures.Count > 0)))
            .AppendLine(Line("- A pass means every row matches the 3.1 column of docs/reference/endpoint-behavior.md, except the {0} pending row(s) listed at the end, which pin today's behavior until their task lands.",
                             rows.Count(row => row.Expected?.IsPending == true)))
            .AppendLine()
            .AppendLine("| Row | Scenarios | Result | What the scenarios show | Intended difference (3.0 → 3.1) | Pending |")
            .AppendLine("| --- | ---: | --- | --- | --- | --- |");
        foreach (RowResult row in rows)
        {
            string result = row.Failures.Count == 0 ? "pass" : string.Format(CultureInfo.InvariantCulture, "**FAIL** ({0})", row.Failures.Count);
            string pending = string.Join("<br>", new[] { row.Expected?.PendingTask, row.Expected?.PendingResearch }.Where(note => note is not null));
            text.AppendLine(Line("| {0} | {1} | {2} | {3} | {4} | {5} |",
                                 row.Row, row.ScenarioCount, result, Cell(row.Expected?.Summary ?? string.Empty), Cell(Deltas(row.Expected)), Cell(pending)));
        }

        AppendPending(text, rows);

        return text.ToString();
    }

    private static void AppendPending(StringBuilder text, IReadOnlyList<RowResult> rows)
    {
        RowResult[] pending = [.. rows.Where(row => row.Expected?.IsPending == true)];
        text.AppendLine()
            .AppendLine("## Pending rows")
            .AppendLine();
        if (pending.Length == 0)
        {
            text.AppendLine("None: every row certifies the behavior table's 3.1 column.");
            return;
        }

        text.AppendLine("| Row | Marker | Task and reason |")
            .AppendLine("| --- | --- | --- |");
        foreach (RowResult row in pending)
        {
            if (row.Expected!.PendingTask is { } task)
            {
                text.AppendLine(Line("| {0} | pendingTask | {1} |", row.Row, Cell(task)));
            }

            if (row.Expected.PendingResearch is { } research)
            {
                text.AppendLine(Line("| {0} | pendingResearch | {1} |", row.Row, Cell(research)));
            }
        }
    }

    private static string Deltas(ExpectedRow? expected)
    {
        if (expected is null)
        {
            return "not listed";
        }

        if (expected.Deltas.Count == 0)
        {
            return "unchanged";
        }

        // Fields that only one version observes (its client creation failed in the other) are listed by name only.
        IEnumerable<string> changed = expected.Deltas.Where(delta => !IsAbsent(delta.From) && !IsAbsent(delta.To))
                                              .Select(delta => $"`{delta.Field}`: {Value(delta.From)} → {Value(delta.To)}")
                                              .Distinct(StringComparer.Ordinal);
        IEnumerable<string> oneSided = new[] { ("3.0", expected.Deltas.Where(delta => IsAbsent(delta.To))), ("3.1", expected.Deltas.Where(delta => IsAbsent(delta.From))) }
            .Where(side => side.Item2.Any())
            .Select(side => $"observed only by {side.Item1}: {string.Join(", ", side.Item2.Select(delta => delta.Field).Distinct(StringComparer.Ordinal))}");

        return string.Join("<br>", changed.Concat(oneSided));
    }

    private static bool IsAbsent(string value) => string.Equals(value, ExpectedDelta.Absent, StringComparison.Ordinal);

    private static string Value(string value) =>
        "`" + (value.Length <= MaxValueLength ? value : value.Remove(MaxValueLength) + "…") + "`";

    private static string Line(string format, params object[] arguments) => string.Format(CultureInfo.InvariantCulture, format, arguments);

    // Split and join, not Replace: .NET Framework has no Replace overload that takes a StringComparison.
    private static string Cell(string text) => string.Join(" ", string.Join("\\|", text.Split('|')).Split('\n'));
}
