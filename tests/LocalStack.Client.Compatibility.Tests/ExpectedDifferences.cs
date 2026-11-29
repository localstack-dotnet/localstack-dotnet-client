using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>Reads <c>expected-differences.json</c>: the intended differences, keyed by behavior-table row.</summary>
internal static class ExpectedDifferences
{
    public static IReadOnlyDictionary<string, ExpectedRow> Read(string path)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        var rows = new Dictionary<string, ExpectedRow>(StringComparer.Ordinal);
        foreach (JsonProperty row in document.RootElement.GetProperty("rows").EnumerateObject())
        {
            ExpectedDelta[] deltas = [.. row.Value.GetProperty("deltas").EnumerateArray().Select(delta => new ExpectedDelta(
                delta.GetProperty("field").GetString()!, delta.GetProperty("from").GetString()!, delta.GetProperty("to").GetString()!))];
            rows.Add(row.Name, new ExpectedRow(row.Name, row.Value.GetProperty("summary").GetString()!, deltas,
                                               Optional(row.Value, "pendingTask"), Optional(row.Value, "pendingResearch")));
        }

        return rows;
    }

    private static string? Optional(JsonElement element, string name) => element.TryGetProperty(name, out JsonElement value) ? value.GetString() : null;
}
