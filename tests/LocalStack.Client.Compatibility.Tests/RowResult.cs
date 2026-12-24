using System.Collections.Generic;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>The comparison result of one behavior-table row.</summary>
internal sealed class RowResult(string row, ExpectedRow? expected)
{
    public string Row { get; } = row;

    public ExpectedRow? Expected { get; } = expected;

    public int ScenarioCount { get; set; }

    public List<string> Failures { get; } = [];
}
