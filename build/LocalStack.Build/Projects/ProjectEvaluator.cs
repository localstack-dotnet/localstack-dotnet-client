using System.Diagnostics;
using System.Text.Json;

namespace LocalStack.Build.Projects;

/// <summary>Asks MSBuild for evaluated values, so a value that Directory.Build.props composes arrives resolved.</summary>
internal sealed class ProjectEvaluator(ICakeEnvironment environment)
{
    private const string TargetFramework = "TargetFramework";
    private const string TargetFrameworks = "TargetFrameworks";
    private const string AssemblyName = "AssemblyName";

    // Projects with this property are published and run as native executables by CI, not by 'dotnet test'.
    private const string RunsAsPublishedExecutable = "LocalStackTestRunsAsPublishedExecutable";

    public string GetProperty(FilePath project, string name)
    {
        // With one property MSBuild prints the bare value.
        string value = Evaluate(project, [name]).Trim();

        return value.Length > 0 ? value : throw new InvalidOperationException($"{project} has no value for {name}.");
    }

    public IReadOnlyList<string> GetTargetFrameworks(FilePath project)
    {
        Dictionary<string, string> properties = GetProperties(project, [TargetFrameworks, TargetFramework]);

        return SplitFrameworks(properties);
    }

    public ProjMetadata ReadTestProject(FilePath project)
    {
        Dictionary<string, string> properties = GetProperties(project, [TargetFrameworks, TargetFramework, AssemblyName, RunsAsPublishedExecutable]);
        bool runsAsPublishedExecutable = string.Equals(properties[RunsAsPublishedExecutable], "true", StringComparison.OrdinalIgnoreCase);

        return new ProjMetadata(project, SplitFrameworks(properties), properties[AssemblyName], runsAsPublishedExecutable);
    }

    private static string[] SplitFrameworks(Dictionary<string, string> properties)
    {
        string several = properties[TargetFrameworks];
        string frameworks = string.IsNullOrWhiteSpace(several) ? properties[TargetFramework] : several;

        return frameworks.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private Dictionary<string, string> GetProperties(FilePath project, string[] names)
    {
        // With several properties MSBuild prints JSON.
        string output = Evaluate(project, names);
        using JsonDocument document = JsonDocument.Parse(output);
        JsonElement properties = document.RootElement.GetProperty("Properties");

        return names.ToDictionary(name => name, name => properties.GetProperty(name).GetString() ?? string.Empty, StringComparer.Ordinal);
    }

    private string Evaluate(FilePath project, string[] names)
    {
        string dotnet = environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ??
                        throw new InvalidOperationException("DOTNET_HOST_PATH is not set; run the build through the dotnet CLI.");

        var startInfo = new ProcessStartInfo(dotnet)
        {
            // Only one redirected output: with two, the build waits for ever when MSBuild fills the one that nobody reads yet.
            RedirectStandardOutput = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("msbuild");
        startInfo.ArgumentList.Add(project.FullPath);

        foreach (string name in names)
        {
            startInfo.ArgumentList.Add($"-getProperty:{name}");
        }

        using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Could not start '{dotnet} msbuild'.");
        string output = process.StandardOutput.ReadToEnd();
        process.WaitForExit();

        return process.ExitCode == 0
            ? output
            : throw new InvalidOperationException($"'dotnet msbuild {project}' exited with code {process.ExitCode}: {output}");
    }
}
