using System.Collections.Generic;
using System.Linq;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>The intended 3.0 to 3.1 differences of one behavior-table row; an empty list means the row is unchanged.</summary>
internal sealed class ExpectedRow(string key, string summary, IReadOnlyList<ExpectedDelta> deltas, string? pendingTask, string? pendingResearch)
{
    public string Key { get; } = key;

    public string Summary { get; } = summary;

    public IReadOnlyList<ExpectedDelta> Deltas { get; } = deltas;

    /// <summary>
    /// <c>"&lt;task&gt;: &lt;reason&gt;"</c>: a task that has not landed and will change this row's 3.1 behavior. Until it
    /// lands the row's deltas pin today's behavior, not the behavior table's decided 3.1 column; the task updates them.
    /// </summary>
    public string? PendingTask { get; } = pendingTask;

    /// <summary><c>"&lt;item&gt;: &lt;reason&gt;"</c>: open research that may change this row's 3.1 behavior.</summary>
    public string? PendingResearch { get; } = pendingResearch;

    /// <summary>The row does not yet certify the behavior table's 3.1 column.</summary>
    public bool IsPending => PendingTask is not null || PendingResearch is not null;

    public ExpectedRow ForFramework(string framework) =>
        new(Key, Summary, [.. Deltas.Where(delta => delta.AppliesTo(framework))], PendingTask, PendingResearch);
}
