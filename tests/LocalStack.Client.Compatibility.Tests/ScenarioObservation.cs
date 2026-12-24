using System.Collections.Generic;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>One scenario's observations from one harness.</summary>
internal sealed class ScenarioObservation(string id, string row, IReadOnlyDictionary<string, string> observations)
{
    public string Id { get; } = id;

    public string Row { get; } = row;

    public IReadOnlyDictionary<string, string> Observations { get; } = observations;
}
