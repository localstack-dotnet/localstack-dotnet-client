using System.Globalization;

namespace LocalStack.Build.RepositoryChecks;

/// <summary>
/// The conditional symbols of a family of target frameworks. Code in an inactive <c>#if</c> region proves nothing, so each
/// file is read once for each family.
/// </summary>
/// <param name="Label">Stands before each text that this reading finds, so that a test keeps its protection on both families.</param>
/// <param name="Symbols">The symbols that the SDK defines for the family.</param>
internal sealed record TargetReading(string Label, IReadOnlyList<string> Symbols)
{
    internal static readonly IReadOnlyList<TargetReading> All =
    [
        new(string.Empty, ["NET", "NETCOREAPP", .. Enumerable.Range(5, 7).Select(static version => string.Create(CultureInfo.InvariantCulture, $"NET{version}_0_OR_GREATER"))]),
        new(".NET Framework: ", ["NETFRAMEWORK", "NET472"]),
    ];
}
