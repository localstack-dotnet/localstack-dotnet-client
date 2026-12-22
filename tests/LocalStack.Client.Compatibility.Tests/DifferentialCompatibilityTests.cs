using System;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>
/// Every everyday 3.0 usage, run against the published 3.0.0 packages and against this source, may differ only as the
/// endpoint behavior table (<c>docs/reference/endpoint-behavior.md</c>) says. The intended differences are in
/// <c>expected-differences.json</c>, keyed by that table's row ids.
/// </summary>
/// <remarks>
/// A pass certifies the behavior table's 3.1 column for every row except the pending rows: a row with a <c>pendingTask</c>
/// or <c>pendingResearch</c> marker pins today's behavior until its task lands, and the run lists those rows in the test's
/// output and in the summary.
/// </remarks>
public sealed class DifferentialCompatibilityTests(DifferentialRun run) : IClassFixture<DifferentialRun>
{
    private static readonly Regex PendingTask = new(@"^(T\d+|D\d+|O-\d+|Catalog PR [A-E])( \([^)]+\))?: \S", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));

    private static readonly Regex PendingResearch = new(@"^(KL-\d+|O-\d+)( \([^)]+\))?: \S", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));

    [Fact]
    public void Harnesses_Should_Differ_Only_In_The_LocalStack_Client_Version()
    {
        Assert.StartsWith("3.0.0+", run.Version30.Versions["localStackClient"], StringComparison.Ordinal);
        Assert.StartsWith("3.0.0+", run.Version30.Versions["localStackClientExtensions"], StringComparison.Ordinal);
        Assert.StartsWith("3.1.", run.Version31.Versions["localStackClient"], StringComparison.Ordinal);
        Assert.StartsWith("3.1.", run.Version31.Versions["localStackClientExtensions"], StringComparison.Ordinal);
        foreach (string key in new[] { "awsSdkCore", "awsSdkSetup", "awsSdkServices", "framework", "targetFramework" })
        {
            Assert.Equal(run.Version30.Versions[key], run.Version31.Versions[key]);
        }
    }

    [Fact]
    public void Every_Difference_Should_Be_Listed_For_Its_Behavior_Table_Row()
    {
        string[] failures = [.. run.Rows.SelectMany(row => row.Failures)];

        Assert.True(failures.Length == 0,
                    $"{failures.Length} difference check(s) failed; summary: {run.SummaryFile}{Environment.NewLine}{string.Join(Environment.NewLine, failures.Take(60))}");
        Assert.NotEmpty(run.Version30.Scenarios);

        string[] pending = [.. run.Rows.Where(row => row.Expected?.IsPending == true)
                                  .Select(row => row.Row + " (" + (row.Expected!.PendingTask ?? row.Expected.PendingResearch) + ")")];
        // Recorded in the test's output, which the TRX keeps, so a green run states what it does not certify.
        TestContext.Current.TestOutputHelper?.WriteLine(pending.Length == 0
            ? "Every row certifies the behavior table's 3.1 column."
            : $"Pending rows pin today's behavior, not the behavior table's 3.1 column, until their task lands: {string.Join("; ", pending)}");
    }

    [Fact]
    public void Every_Pending_Row_Should_Name_Its_Task_And_Every_Row_A_Reason()
    {
        foreach (ExpectedRow row in ExpectedDifferences.Read(ExpectedDifferences.DefaultPath).Values)
        {
            Assert.False(string.IsNullOrWhiteSpace(row.Summary), $"Row {row.Key} has no summary.");
            Assert.True(row.PendingTask is null || PendingTask.IsMatch(row.PendingTask),
                        $"Row {row.Key}: pendingTask '{row.PendingTask}' must read '<task>: <reason>', the task being T<n>, D<n>, O-<n> or Catalog PR <letter>.");
            Assert.True(row.PendingResearch is null || PendingResearch.IsMatch(row.PendingResearch),
                        $"Row {row.Key}: pendingResearch '{row.PendingResearch}' must read '<item>: <reason>', the item being KL-<n> or O-<n>.");
        }
    }
}
