using System.Globalization;

namespace LocalStack.Build.RepositoryChecks;

/// <summary>One violation: the repository-relative file, its 1-based line, and what is wrong with the fix.</summary>
internal sealed record Finding(string File, int Line, string Message)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"{File}:{Line}: {Message}");
}
