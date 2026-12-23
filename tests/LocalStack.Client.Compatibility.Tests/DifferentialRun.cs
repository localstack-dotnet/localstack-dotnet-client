using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>Runs both harnesses once per test run, compares them and writes the Markdown summary.</summary>
/// <remarks>
/// The observations and the summary go to <c>differential-&lt;framework&gt;</c> under the test results directory, so a failing
/// run leaves its evidence next to the TRX file. The empty AWS profile files are deleted when each harness exits.
/// </remarks>
// slopwatch-ignore: SW002 xUnit injects class fixtures into public test classes, so the fixture is public too.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "The fixture of a public xUnit test class.")]
public sealed class DifferentialRun
{
    public const string V30 = "LocalStack.Client.Compat.Harness.V30";
    public const string V31 = "LocalStack.Client.Compat.Harness.V31";

    public DifferentialRun()
    {
        string framework = HarnessProcess.TargetFramework;
        WorkDirectory = Path.Combine(HarnessProcess.ResultsDirectory(), "differential-" + framework.Replace('.', '-'));
        Directory.CreateDirectory(WorkDirectory);
        string scenarioFile = Path.Combine(AppContext.BaseDirectory, "scenarios.json");

        Version30 = HarnessProcess.Run(V30, scenarioFile, WorkDirectory);
        Version31 = HarnessProcess.Run(V31, scenarioFile, WorkDirectory);
        Rows = DifferenceComparer.Compare(Version30, Version31, ExpectedDifferences.Read(ExpectedDifferences.DefaultPath));
        SummaryFile = Path.Combine(WorkDirectory, "summary.md");
        File.WriteAllText(SummaryFile, SummaryWriter.Write(Version30, Version31, Rows));
        // The canary workflow puts this sentence on its run page.
        File.WriteAllText(Path.Combine(WorkDirectory, "verdict.txt"), SummaryWriter.Verdict(Version30, Version31, Rows) + Environment.NewLine);
    }

    public string WorkDirectory { get; }

    internal HarnessRun Version30 { get; }

    internal HarnessRun Version31 { get; }

    internal IReadOnlyList<RowResult> Rows { get; }

    public string SummaryFile { get; }
}
