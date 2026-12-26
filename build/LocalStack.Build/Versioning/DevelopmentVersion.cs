using System.Globalization;

namespace LocalStack.Build.Versioning;

/// <summary>The version of a package that is not a release: base version, label, date and commit, such as 4.0.0-preview.20261130.a1b2c3d.</summary>
internal static class DevelopmentVersion
{
    /// <summary>Branches under this prefix are integration branches; their builds are previews of the next release.</summary>
    private const string ReleaseBranchPrefix = "release/";

    public static string Create(string baseVersion, string label, DateTime buildDate, string commitSha)
    {
        string date = buildDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var version = $"{baseVersion}-{label}.{date}.{commitSha}";

        // NuGet consumes this string, so NuGet judges it: here, with the value in the message, and not at 'dotnet pack'.
        // The base version is judged alone too: '4.0.0-' becomes valid when a label follows it.
        return NuGetVersion.TryParse(baseVersion, out NuGetVersion? _) && NuGetVersion.TryParse(version, out NuGetVersion? _)
            ? version
            : throw new InvalidOperationException($"The base version '{baseVersion}' and the package version '{version}' must both be valid NuGet versions.");
    }

    /// <summary>Gives <c>preview</c> for an integration branch, <c>nightly</c> for the default branch, and the name of any other branch.</summary>
    public static string GetLabel(string branchName, string defaultBranch)
    {
        if (branchName.StartsWith(ReleaseBranchPrefix, StringComparison.Ordinal))
        {
            return "preview";
        }

        return string.Equals(branchName, defaultBranch, StringComparison.Ordinal) ? "nightly" : ToIdentifier(branchName);
    }

    /// <summary>Makes a text safe as one pre-release identifier.</summary>
    /// <remarks>
    /// An identifier has only <c>[0-9A-Za-z-]</c>, and a numeric one has no leading zero, which a time of day or a commit of digits only can
    /// have. NuGet decides whether it accepts the identifier, and only one that it rejects gets a prefix.
    /// </remarks>
    public static string ToIdentifier(string text)
    {
        var builder = new StringBuilder(text.Length);

        foreach (char character in text)
        {
            builder.Append(char.IsAsciiLetterOrDigit(character) || character == '-' ? character : '-');
        }

        var identifier = builder.ToString();

        return NuGetVersion.TryParse($"0.0.0-{identifier}", out NuGetVersion? _) ? identifier : $"g{identifier}";
    }
}
