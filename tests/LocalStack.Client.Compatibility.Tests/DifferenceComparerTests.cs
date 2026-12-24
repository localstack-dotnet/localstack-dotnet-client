using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>The comparer's own rules, on synthetic observations: what fails, and what each failure names.</summary>
public sealed class DifferenceComparerTests
{
    private const string Row = "B4";
    private const string ModernBooleanFailure = "System.InvalidOperationException > System.FormatException > System.FormatException: String 'yes' was not recognized as a valid Boolean.";
    private const string FrameworkBooleanFailure = "System.InvalidOperationException > System.FormatException > System.FormatException: String was not recognized as a valid Boolean.";

    private static bool IsNetFramework => string.Equals(HarnessProcess.TargetFramework, "net472", StringComparison.Ordinal);

    [Theory, InlineData(false), InlineData(true)]
    public void Delta_For_Another_Framework_Should_Be_Neither_Required_Nor_Accepted(bool attemptMatch)
    {
        string other = IsNetFramework ? ModernBooleanFailure : FrameworkBooleanFailure;
        var expected = Expect(BooleanCreationDelta(other));

        string[] failures = Failures(Observe(("creation", attemptMatch ? other : "ok")), Observe(("creation", "ok")), expected);
        Assert.Equal(
            attemptMatch ? [$"Scenario g/Interface/S3 (row B4): field creation differs, 3.0 '{other}', 3.1 'ok', and expected-differences.json lists no delta for it."] : [],
            failures, StringComparer.Ordinal);
    }

    [Fact]
    public void Delta_For_The_Current_Framework_Should_Be_Required()
    {
        string current = IsNetFramework ? FrameworkBooleanFailure : ModernBooleanFailure;
        string other = IsNetFramework ? ModernBooleanFailure : FrameworkBooleanFailure;
        var expected = Expect(BooleanCreationDelta(current), BooleanCreationDelta(other));

        Assert.Equal(
            [$"Scenario g/Interface/S3 (row B4): field creation is 3.0 'ok', 3.1 'ok', which none of the row's listed deltas for the field matches: creation: '{current}' -> 'ok'.",
             $"Row B4: the listed delta creation: '{current}' -> 'ok' happened in no scenario."],
            Failures(Observe(("creation", "ok")), Observe(("creation", "ok")), expected), StringComparer.Ordinal);
        Assert.Equal<string>([], Failures(Observe(("creation", current)), Observe(("creation", "ok")), expected));
    }

    [Fact]
    public void Unscoped_Delta_Should_Keep_Exact_Values_And_Be_Required_Alongside_Scoped_Deltas()
    {
        string other = IsNetFramework ? ModernBooleanFailure : FrameworkBooleanFailure;
        var expected = Expect(BooleanCreationDelta(other), new ExpectedDelta("config.proxy", "A", "none"));
        HarnessRun v30 = Observe(("creation", "ok"), ("config.proxy", "A"));

        Assert.Equal<string>([], Failures(v30, Observe(("creation", "ok"), ("config.proxy", "none")), expected));
        Assert.Equal(
            ["Scenario g/Interface/S3 (row B4): field config.proxy is 3.0 'A', 3.1 'A', which none of the row's listed deltas for the field matches: config.proxy: 'A' -> 'none'.",
             "Row B4: the listed delta config.proxy: 'A' -> 'none' happened in no scenario."],
            Failures(v30, Observe(("creation", "ok"), ("config.proxy", "A")), expected), StringComparer.Ordinal);
    }

    private static ExpectedDelta BooleanCreationDelta(string from) =>
        ExpectedDifferences.Read(ExpectedDifferences.DefaultPath)["B20/non-boolean"].Deltas
                           .Single(delta => string.Equals(delta.Field, "creation", StringComparison.Ordinal) &&
                                            string.Equals(delta.From, from, StringComparison.Ordinal));

    [Fact]
    public void Unlisted_Difference_Should_Fail_Naming_Scenario_Row_And_Field()
    {
        string[] failures = Failures(Observe(("config.proxy", "A")), Observe(("config.proxy", "none")), Expect());

        string failure = Assert.Single(failures);
        Assert.Contains("Scenario g/Interface/S3 (row B4): field config.proxy differs, 3.0 'A', 3.1 'none'", failure, StringComparison.Ordinal);
    }

    [Fact]
    public void Listed_Delta_That_Does_Not_Happen_Should_Fail()
    {
        string failures = string.Join("\n", Failures(Observe(("config.proxy", "A")), Observe(("config.proxy", "A")), Expect(new ExpectedDelta("config.proxy", "A", "none"))));

        Assert.Contains("field config.proxy is 3.0 'A', 3.1 'A', which none of the row's listed deltas", failures, StringComparison.Ordinal);
        Assert.Contains("Row B4: the listed delta config.proxy: 'A' -> 'none' happened in no scenario.", failures, StringComparison.Ordinal);
    }

    [Fact]
    public void Listed_Delta_Should_Pass_Only_With_Its_Exact_Values()
    {
        var expected = Expect(new ExpectedDelta("config.proxy", "A", "none"));

        Assert.Empty(Failures(Observe(("config.proxy", "A")), Observe(("config.proxy", "none")), expected));
        Assert.NotEmpty(Failures(Observe(("config.proxy", "B")), Observe(("config.proxy", "none")), expected));
    }

    [Fact]
    public void Absent_Field_Should_Match_Only_A_Delta_That_Lists_It_As_Absent()
    {
        var expected = Expect(new ExpectedDelta("creation", ExpectedDelta.Absent, "ok"));

        Assert.Empty(Failures(Observe(), Observe(("creation", "ok")), expected));
        Assert.NotEmpty(Failures(Observe(("creation", "failed")), Observe(("creation", "ok")), expected));
    }

    [Fact]
    public void Row_Without_An_Expected_Entry_Should_Fail()
    {
        string[] failures = Failures(Observe(), Observe(), new Dictionary<string, ExpectedRow>(StringComparer.Ordinal));

        Assert.Contains(failures, failure => failure.StartsWith("Row B4: no entry in expected-differences.json", StringComparison.Ordinal));
    }

    [Fact]
    public void Expected_Row_Without_A_Scenario_Should_Fail()
    {
        var expected = Expect();
        expected.Add("B99", new ExpectedRow("B99", "unused", [], null, null));

        Assert.Contains(Failures(Observe(), Observe(), expected), failure => failure.StartsWith("Row B99: expected-differences.json lists it, but no scenario exercises it.", StringComparison.Ordinal));
    }

    [Fact]
    public void Scenario_Only_One_Harness_Ran_Should_Fail()
    {
        var v30 = new HarnessRun(new Dictionary<string, string>(StringComparer.Ordinal), [Scenario("g/Interface/S3"), Scenario("g/Interface/SNS")]);
        var v31 = new HarnessRun(new Dictionary<string, string>(StringComparer.Ordinal), [Scenario("g/Interface/S3")]);

        string[] failures = [.. DifferenceComparer.Compare(v30, v31, Expect()).SelectMany(row => row.Failures)];

        Assert.Contains("Scenario g/Interface/SNS (row B4): only the 3.0 harness ran it.", failures, StringComparer.Ordinal);
    }

    [Fact]
    public void Row_Keys_Should_Sort_Naturally()
    {
        string[] keys = ["B10", "B4/blank-region", "IR-2", "B4", "B26/auto-detected", "B26"];

        Assert.Equal(["B4", "B4/blank-region", "B10", "B26", "B26/auto-detected", "IR-2"], keys.OrderBy(key => key, RowKeyComparer.Instance), StringComparer.Ordinal);
    }

    private static string[] Failures(HarnessRun v30, HarnessRun v31, IReadOnlyDictionary<string, ExpectedRow> expected) =>
        [.. DifferenceComparer.Compare(v30, v31, expected).SelectMany(row => row.Failures)];

    private static HarnessRun Observe(params (string Field, string Value)[] observations) =>
        new(new Dictionary<string, string>(StringComparer.Ordinal), [Scenario("g/Interface/S3", observations)]);

    private static ScenarioObservation Scenario(string id, params (string Field, string Value)[] observations) =>
        new(id, Row, observations.ToDictionary(observation => observation.Field, observation => observation.Value, StringComparer.Ordinal));

    private static Dictionary<string, ExpectedRow> Expect(params ExpectedDelta[] deltas) =>
        new(StringComparer.Ordinal) { [Row] = new ExpectedRow(Row, "test row", deltas, null, null) };
}
