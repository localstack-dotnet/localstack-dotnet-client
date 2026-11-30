using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>Reads <c>expected-differences.json</c>: the intended differences, keyed by the row ids of <c>docs/reference/endpoint-behavior.md</c>.</summary>
internal static class ExpectedDifferences
{
    private static readonly string[] RowProperties = ["summary", "deltas", "pendingTask", "pendingResearch"];

    /// <summary>The file next to the test assembly.</summary>
    public static string DefaultPath => Path.Combine(AppContext.BaseDirectory, "expected-differences.json");

    public static IReadOnlyDictionary<string, ExpectedRow> Read(string path)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        var rows = new Dictionary<string, ExpectedRow>(StringComparer.Ordinal);
        foreach (JsonProperty row in document.RootElement.GetProperty("rows").EnumerateObject())
        {
            // A misspelled marker such as "pendingtask" would otherwise be ignored and the row read as decided.
            string? unknown = row.Value.EnumerateObject().Select(property => property.Name).FirstOrDefault(name => !RowProperties.Contains(name, StringComparer.Ordinal));
            if (unknown is not null)
            {
                throw new InvalidDataException(string.Format(CultureInfo.InvariantCulture, "Row {0} has the unknown property '{1}'.", row.Name, unknown));
            }

            ExpectedDelta[] deltas = [.. row.Value.GetProperty("deltas").EnumerateArray().Select(delta => new ExpectedDelta(
                delta.GetProperty("field").GetString()!, delta.GetProperty("from").GetString()!, delta.GetProperty("to").GetString()!,
                Optional(delta, "targetFramework")))];
            rows.Add(row.Name, new ExpectedRow(row.Name, row.Value.GetProperty("summary").GetString()!, deltas,
                                               Optional(row.Value, "pendingTask"), Optional(row.Value, "pendingResearch")));
        }

        return rows;
    }

    private static string? Optional(JsonElement element, string name) => element.TryGetProperty(name, out JsonElement value) ? value.GetString() : null;
}
