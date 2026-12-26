using System.Text.Json;

namespace LocalStack.Build.Projects;

/// <summary>Asks MSBuild for evaluated values, so a value that Directory.Build.props composes arrives resolved.</summary>
internal sealed class ProjectEvaluator(ICakeContext context)
{
    private const string TargetFramework = "TargetFramework";
    private const string TargetFrameworks = "TargetFrameworks";
    private const string AssemblyName = "AssemblyName";

    /// <summary>Projects with this property are published and run as native executables by CI, not by 'dotnet test'.</summary>
    private const string RunsAsPublishedExecutable = "LocalStackTestRunsAsPublishedExecutable";

    public string GetProperty(FilePath project, string name)
    {
        // With one property MSBuild prints the bare value.
        var value = Evaluate(project, [name]).Trim();

        return value.Length > 0 ? value : throw new InvalidOperationException($"{project} has no value for {name}.");
    }

    public IReadOnlyList<string> GetTargetFrameworks(FilePath project)
    {
        var properties = GetProperties(project, [TargetFrameworks, TargetFramework]);

        return SplitFrameworks(properties);
    }

    public ProjMetadata ReadTestProject(FilePath project)
    {
        var properties = GetProperties(project, [TargetFrameworks, TargetFramework, AssemblyName, RunsAsPublishedExecutable]);
        var runsAsPublishedExecutable = string.Equals(properties[RunsAsPublishedExecutable], "true", StringComparison.OrdinalIgnoreCase);

        return new ProjMetadata(project, SplitFrameworks(properties), properties[AssemblyName], runsAsPublishedExecutable);
    }

    private static string[] SplitFrameworks(Dictionary<string, string> properties)
    {
        var several = properties[TargetFrameworks];
        var frameworks = string.IsNullOrWhiteSpace(several) ? properties[TargetFramework] : several;

        return frameworks.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    private Dictionary<string, string> GetProperties(FilePath project, string[] names)
    {
        // With several properties MSBuild prints JSON.
        var output = Evaluate(project, names);
        using var document = JsonDocument.Parse(output);
        var properties = document.RootElement.GetProperty("Properties");

        return names.ToDictionary(name => name, name => properties.GetProperty(name).GetString() ?? string.Empty, StringComparer.Ordinal);
    }

    private string Evaluate(FilePath project, string[] names)
    {
        var settings = new DotNetMSBuildSettings();

        foreach (var name in names)
        {
            settings.WithGetProperty(name);
        }

        var output = string.Empty;
        context.DotNetMSBuild(project.FullPath, settings, lines => output = string.Join('\n', lines));

        return output;
    }
}
