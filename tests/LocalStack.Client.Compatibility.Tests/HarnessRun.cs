using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>The parsed output of one harness: the versions it ran with and every scenario's observations.</summary>
internal sealed class HarnessRun(IReadOnlyDictionary<string, string> versions, IReadOnlyList<ScenarioObservation> scenarios)
{
    public IReadOnlyDictionary<string, string> Versions { get; } = versions;

    public IReadOnlyList<ScenarioObservation> Scenarios { get; } = scenarios;

    public static HarnessRun Read(string path)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        JsonElement root = document.RootElement;

        return new HarnessRun(Strings(root.GetProperty("versions")),
                              [.. root.GetProperty("scenarios").EnumerateArray().Select(scenario => new ScenarioObservation(
                                  scenario.GetProperty("id").GetString()!,
                                  scenario.GetProperty("row").GetString()!,
                                  Strings(scenario.GetProperty("observations"))))]);
    }

    private static Dictionary<string, string> Strings(JsonElement element) =>
        element.EnumerateObject().ToDictionary(property => property.Name, property => property.Value.GetString()!, StringComparer.Ordinal);
}
