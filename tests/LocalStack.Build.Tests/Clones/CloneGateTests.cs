using System.Text.Json.Nodes;
using LocalStack.Build.Clones;

namespace LocalStack.Build.Tests.Clones;

public sealed class CloneGateTests
{
    private const string Detector = "build/jscpd/node_modules/jscpd/run-jscpd.js";

    private readonly BuildScenario _scenario = new BuildScenario().With(Detector, string.Empty);

    [Fact]
    public void Gate_Should_Accept_The_Copies_Of_The_Lists() => Assert.Empty(Find(_ => { }));

    [Fact]
    public void Gate_Should_Name_Both_Places_Of_A_New_Copy()
    {
        var found = Find(run => run.IsNew = true);

        Assert.Equal("new copy: tests/A.cs:1-9 and tests/B.cs:2-10. Give the code one place.", Assert.Single(found));
    }

    [Fact]
    public void Gate_Should_Refuse_A_List_That_Names_A_Copy_Which_Is_Gone() =>
        Assert.Contains("tests.baseline.json: the copy accepted is gone", Assert.Single(Find(run => run.Fingerprint = "another")), StringComparison.Ordinal);

    [Fact]
    public void Gate_Should_Refuse_More_Copies_Than_The_Ceiling() =>
        Assert.Contains("the ceiling is 4.5 %", Assert.Single(Find(run => run.Percentage = 5.01)), StringComparison.Ordinal);

    [Fact]
    public void Gate_Should_Refuse_A_Run_That_Read_No_File() => Assert.Contains("read no file", Assert.Single(Find(run => run.Sources = 0)), StringComparison.Ordinal);

    [Fact]
    public void Gate_Should_Pass_On_The_Failure_Of_The_Detector()
    {
        _scenario.ExitCode = 3;

        Assert.All(Find(_ => { }), failure => Assert.Contains("exit code 3", failure, StringComparison.Ordinal));
    }

    [Fact]
    public void Gate_Should_Not_Take_A_Missing_Report_For_A_Clean_Folder() => Assert.Throws<CakeException>(() => Find(run => run.WritesReport = false));

    [Fact]
    public void Gate_Should_Say_How_To_Install_The_Detector()
    {
        _scenario.Delete(Detector);

        var error = Assert.Throws<CakeException>(() => Find(_ => { }));

        Assert.Contains("npm ci", error.Message, StringComparison.Ordinal);
    }

    /// <summary>Only the last folder gets the fault, so a gate that stops early finds nothing.</summary>
    private IReadOnlyList<string> Find(Action<Run> plant)
    {
        foreach (var folder in new[] { "src", "build", "tests" })
        {
            _scenario.With($"build/jscpd/{folder}.baseline.json", """{"version":1,"fingerprints":{"accepted":1}}""");
        }

        _scenario.OnStart = settings =>
        {
            var folder = settings.Arguments.Render().Split(' ')[1];
            var run = new Run();

            if (string.Equals(folder, "tests", StringComparison.Ordinal))
            {
                plant(run);
            }

            if (run.WritesReport)
            {
                _scenario.With($"artifacts/clones/{folder}/jscpd-report.json", run.ToReport()).With($"artifacts/clones/{folder}/jscpd-report.sarif", run.ToFingerprints());
            }
        };

        return new CloneGate(_scenario.Context).Find(acceptAll: false);
    }

    /// <summary>What jscpd writes about one folder with one copy.</summary>
    private sealed class Run
    {
        public bool WritesReport { get; set; } = true;

        public bool IsNew { get; set; }

        public string Fingerprint { get; set; } = "accepted";

        public double Percentage { get; set; } = 0.1;

        public int Sources { get; set; } = 2;

        public string ToReport() => new JsonObject
        {
            ["duplicates"] = new JsonArray(new JsonObject
            {
                ["isNew"] = IsNew,
                ["firstFile"] = new JsonObject { ["name"] = "A.cs", ["start"] = 1, ["end"] = 9 },
                ["secondFile"] = new JsonObject { ["name"] = "B.cs", ["start"] = 2, ["end"] = 10 },
            }),
            ["statistics"] = new JsonObject { ["total"] = new JsonObject { ["clones"] = 1, ["percentage"] = Percentage, ["sources"] = Sources } },
        }.ToJsonString();

        public string ToFingerprints() =>
            $$$"""{"runs":[{"results":[{"partialFingerprints":{"jscpdCloneHash/v1":"{{{Fingerprint}}}"}}]}]}""";
    }
}
