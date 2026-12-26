namespace LocalStack.Build.Clones;

/// <summary>One folder that the clone gate reads.</summary>
/// <param name="Folder">The folder from the root of the repository. It also names the list of accepted copies.</param>
/// <param name="Ceiling">The highest percentage of copied lines, or null when only the list counts.</param>
internal sealed record CloneScope(string Folder, double? Ceiling)
{
    /// <summary>The committed list of the copies that stay, as fingerprints of jscpd.</summary>
    internal string Accepted => $"{CloneGate.DetectorFolder}/{Folder}.baseline.json";
}
