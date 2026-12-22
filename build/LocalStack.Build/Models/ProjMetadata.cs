
namespace LocalStack.Build.Models;

internal sealed record ProjMetadata(string DirectoryPath, string CsProjPath, IEnumerable<string> TargetFrameworks, string AssemblyName, bool RunsAsPublishedExecutable);
