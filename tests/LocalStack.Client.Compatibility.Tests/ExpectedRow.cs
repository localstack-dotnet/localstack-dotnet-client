using System.Collections.Generic;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>The intended 3.0 to 3.1 differences of one behavior-table row; an empty list means the row is unchanged.</summary>
internal sealed class ExpectedRow(string key, string summary, IReadOnlyList<ExpectedDelta> deltas, string? pendingTask, string? pendingResearch)
{
    public string Key { get; } = key;

    public string Summary { get; } = summary;

    public IReadOnlyList<ExpectedDelta> Deltas { get; } = deltas;

    /// <summary>A later task that changes this row's 3.1 behavior and updates its deltas in the same change.</summary>
    public string? PendingTask { get; } = pendingTask;

    /// <summary>Open research that may change this row's 3.1 behavior.</summary>
    public string? PendingResearch { get; } = pendingResearch;
}
