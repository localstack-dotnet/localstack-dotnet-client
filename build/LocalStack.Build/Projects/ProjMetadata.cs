namespace LocalStack.Build.Projects;

internal sealed record ProjMetadata(FilePath CsProjPath, IReadOnlyList<string> TargetFrameworks, string AssemblyName, bool RunsAsPublishedExecutable)
{
    public bool IsFunctional => string.Equals(AssemblyName, "LocalStack.Client.Functional.Tests", StringComparison.Ordinal);
}
