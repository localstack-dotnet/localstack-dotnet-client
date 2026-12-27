using LocalStack.Build.ServiceCatalog;

namespace LocalStack.Build.SourceRules;

/// <summary>Reads the files of the repository and asks each source rule about them.</summary>
internal sealed class SourceCheck(BuildContext context)
{
    private static readonly string[] Folders = ["src", "build", "tests"];
    private static readonly string[] Kinds = ["*.cs", "*.csproj", "*.props", "*.targets"];

    /// <summary>The endings by which the compiler takes a file for generated.</summary>
    private static readonly string[] GeneratedNames = [".g.cs", ".g.i.cs", ".generated.cs", ".designer.cs"];

    /// <summary>The two files that may set an analyzer.</summary>
    private static readonly string[] Settings = [".editorconfig", ".globalconfig"];

    private readonly DirectoryPath _root = context.MakeAbsolute(context.SolutionRoot);

    /// <summary>Returns one line for each place that breaks a rule.</summary>
    internal IReadOnlyList<string> Find()
    {
        string[] patterns = [.. Folders.SelectMany(folder => Kinds.Select(kind => $"{folder}/**/{kind}")), "*.props", "*.targets"];
        var files = patterns.SelectMany(GetFiles).ToList();

        // Without this a wrong folder or pattern would read as a clean repository.
        if (files.Count == 0)
        {
            throw new CakeException($"No source file was found under {_root}.");
        }

        return
        [
            .. files.SelectMany(CheckFile),
            .. Settings.SelectMany(CheckSettings),
            // A response file gives switches to every build, such as -p:TreatWarningsAsErrors=false.
            .. Folders.Select(folder => $"{folder}/**/").Prepend(string.Empty)
                      .SelectMany(folder => GetFiles($"{folder}.editorconfig").Concat(GetFiles($"{folder}.globalconfig")).Concat(GetFiles($"{folder}*.globalconfig"))
                                                                              .Concat(GetFiles($"{folder}*.rsp")))
                      .Select(GetPath).Except(Settings, StringComparer.Ordinal)
                      .Select(path => $"{path}: only {string.Join(" and ", Settings)} of the root may change what the build checks."),
        ];
    }

    private IEnumerable<string> CheckSettings(string path) =>
        AnalyzerSettingsRule.Find(path, context.FileSystem.GetFile(_root.CombineWithFilePath(path)).ReadAllText(), glob => GetFiles(glob).Any());

    private IEnumerable<string> CheckFile(FilePath file)
    {
        var path = GetPath(file);

        // The target generate-catalog writes these files, and check-catalog compares them.
        if (ServiceCatalogFiles.GeneratedPaths.Contains(path, StringComparer.Ordinal))
        {
            return [];
        }

        if (GeneratedNames.Any(name => path.EndsWith(name, StringComparison.OrdinalIgnoreCase)))
        {
            return [$"{path}: with this name no analyzer reads the file. Give it another one."];
        }

        var text = context.FileSystem.GetFile(file).ReadAllText();
        var isCode = path.EndsWith(".cs", StringComparison.Ordinal);

        return [.. SuppressionRule.Find(path, text), .. isCode ? FileSizeRule.Find(path, text) : []];
    }

    private IEnumerable<FilePath> GetFiles(string pattern) =>
        context.GetFiles($"{_root}/{pattern}").Where(file => !file.Segments.Any(segment => segment is "bin" or "obj" or "TestResults"));

    private string GetPath(FilePath file) => _root.GetRelativePath(file).FullPath;
}
