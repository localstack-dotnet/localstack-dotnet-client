using System;
using System.Globalization;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>One intended field difference: 3.0 shows <see cref="From" />, 3.1 shows <see cref="To" />.</summary>
/// <remarks>
/// Values match exactly. <see cref="Absent" /> means the harness did not observe the field, for example because client
/// creation threw. A field whose value varies across a row's scenarios gets one delta per value pair.
/// </remarks>
internal sealed class ExpectedDelta(string field, string from, string to, string? targetFramework = null)
{
    public const string Absent = "<absent>";

    public string Field { get; } = field;

    public string From { get; } = from;

    public string To { get; } = to;

    public bool AppliesTo(string framework) => targetFramework is null || string.Equals(targetFramework, framework, StringComparison.Ordinal);

    public bool Matches(string v30, string v31) => string.Equals(From, v30, StringComparison.Ordinal) && string.Equals(To, v31, StringComparison.Ordinal);

    public override string ToString() => string.Format(CultureInfo.InvariantCulture, "{0}: '{1}' -> '{2}'", Field, From, To);
}
