using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>
/// Compares the two harnesses scenario by scenario. A field that differs must match a delta its row lists; a listed delta
/// must hold in every scenario of the row that observes the field, and in at least one scenario.
/// </summary>
internal static class DifferenceComparer
{
    public static IReadOnlyList<RowResult> Compare(HarnessRun v30, HarnessRun v31, IReadOnlyDictionary<string, ExpectedRow> expected)
    {
        var rows = new SortedDictionary<string, RowResult>(RowKeyComparer.Instance);
        Dictionary<string, ScenarioObservation> byId31 = v31.Scenarios.ToDictionary(scenario => scenario.Id, StringComparer.Ordinal);
        var matchedDeltas = new HashSet<ExpectedDelta>();

        foreach (ScenarioObservation scenario30 in v30.Scenarios)
        {
            RowResult row = RowFor(rows, scenario30.Row, expected);
            row.ScenarioCount++;
            if (!byId31.TryGetValue(scenario30.Id, out ScenarioObservation? scenario31))
            {
                row.Failures.Add($"Scenario {scenario30.Id} (row {row.Row}): only the 3.0 harness ran it.");
                continue;
            }

            if (!string.Equals(scenario30.Row, scenario31.Row, StringComparison.Ordinal))
            {
                row.Failures.Add($"Scenario {scenario30.Id}: the 3.0 harness files it under {scenario30.Row}, the 3.1 harness under {scenario31.Row}.");
                continue;
            }

            if (row.Expected is not null)
            {
                CompareScenario(scenario30, scenario31, row, matchedDeltas);
            }
        }

        HashSet<string> ids30 = new(v30.Scenarios.Select(scenario => scenario.Id), StringComparer.Ordinal);
        foreach (ScenarioObservation scenario31 in v31.Scenarios.Where(scenario => !ids30.Contains(scenario.Id)))
        {
            RowFor(rows, scenario31.Row, expected).Failures.Add($"Scenario {scenario31.Id} (row {scenario31.Row}): only the 3.1 harness ran it.");
        }

        foreach (RowResult row in rows.Values.Where(row => row.Expected is not null))
        {
            row.Failures.AddRange(row.Expected!.Deltas.Where(delta => !matchedDeltas.Contains(delta))
                                     .Select(delta => $"Row {row.Row}: the listed delta {delta} happened in no scenario."));
        }

        foreach (ExpectedRow unused in expected.Values.Where(entry => !rows.ContainsKey(entry.Key)))
        {
            RowResult row = RowFor(rows, unused.Key, expected);
            row.Failures.Add($"Row {row.Row}: expected-differences.json lists it, but no scenario exercises it.");
        }

        return [.. rows.Values];
    }

    private static RowResult RowFor(SortedDictionary<string, RowResult> rows, string key, IReadOnlyDictionary<string, ExpectedRow> expected)
    {
        if (!rows.TryGetValue(key, out RowResult? row))
        {
            expected.TryGetValue(key, out ExpectedRow? entry);
            row = new RowResult(key, entry?.ForFramework(HarnessProcess.TargetFramework));
            if (entry is null)
            {
                row.Failures.Add($"Row {key}: no entry in expected-differences.json; add the row with its deltas, or an empty list if it is unchanged.");
            }

            rows.Add(key, row);
        }

        return row;
    }

    private static void CompareScenario(ScenarioObservation scenario30, ScenarioObservation scenario31, RowResult row, HashSet<ExpectedDelta> matchedDeltas)
    {
        IEnumerable<string> fields = scenario30.Observations.Keys.Union(scenario31.Observations.Keys, StringComparer.Ordinal).OrderBy(field => field, StringComparer.Ordinal);
        foreach (string field in fields)
        {
            string v30 = Value(scenario30, field);
            string v31 = Value(scenario31, field);
            List<ExpectedDelta> listed = [.. row.Expected!.Deltas.Where(delta => string.Equals(delta.Field, field, StringComparison.Ordinal))];
            ExpectedDelta? match = listed.Find(delta => delta.Matches(v30, v31));
            if (match is not null)
            {
                matchedDeltas.Add(match);
            }
            else if (listed.Count > 0)
            {
                row.Failures.Add(string.Format(CultureInfo.InvariantCulture,
                    "Scenario {0} (row {1}): field {2} is 3.0 '{3}', 3.1 '{4}', which none of the row's listed deltas for the field matches: {5}.",
                    scenario30.Id, row.Row, field, v30, v31, string.Join("; ", listed)));
            }
            else if (!string.Equals(v30, v31, StringComparison.Ordinal))
            {
                row.Failures.Add(string.Format(CultureInfo.InvariantCulture,
                    "Scenario {0} (row {1}): field {2} differs, 3.0 '{3}', 3.1 '{4}', and expected-differences.json lists no delta for it.",
                    scenario30.Id, row.Row, field, v30, v31));
            }
        }
    }

    private static string Value(ScenarioObservation scenario, string field) =>
        scenario.Observations.TryGetValue(field, out string? value) ? value : ExpectedDelta.Absent;
}
