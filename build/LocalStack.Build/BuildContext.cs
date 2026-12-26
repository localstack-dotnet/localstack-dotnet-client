namespace LocalStack.Build;

#pragma warning disable CA1515 // The exported Cake tasks expose this context in their base type and Run signature.
public sealed class BuildContext : FrostingContext
#pragma warning restore CA1515
{
    public const string LocalStackClientProjName = "LocalStack.Client";
    public const string LocalStackClientExtensionsProjName = "LocalStack.Client.Extensions";

    public const string GitHubPackageSource = "github";
    public const string NuGetPackageSource = "nuget";
    public const string MyGetPackageSource = "myget";

    private readonly ProjectEvaluator _projects;

    // Cached package versions to ensure consistency across pack/publish operations
    private string? _clientPackageVersion;
    private string? _extensionsPackageVersion;

    public BuildContext(ICakeContext context) : base(context)
    {
        _projects = new ProjectEvaluator(Environment);

        BuildConfiguration = context.Argument("config", "Release");
        ForceBuild = context.Argument("force-build", defaultValue: false);
        ForceRestore = context.Argument("force-restore", defaultValue: false);
        PackageVersion = context.Argument("package-version", "x.x.x");
        ClientVersion = context.Argument("client-version", default(string));
        PackageId = context.Argument("package-id", default(string));
        PackageSecret = context.Argument("package-secret", default(string));
        PackageSource = context.Argument("package-source", GitHubPackageSource);
        SkipFunctionalTest = context.Argument("skipFunctionalTest", defaultValue: true);
        SkipAuthenticatedFunctionalTest = context.Argument("skipAuthenticatedFunctionalTest", defaultValue: false);

        UseDirectoryPropsVersion = context.Argument("use-directory-props-version", defaultValue: false);
        BranchName = context.Argument("branch-name", string.Empty);
        DefaultBranch = context.Argument<string?>("default-branch", null);

        AwsSetupTrack = context.Argument("aws-setup-track", "current");

        var sourceBuilder = ImmutableDictionary.CreateBuilder<string, string>(StringComparer.Ordinal);
        sourceBuilder.AddRange([
            new KeyValuePair<string, string>(MyGetPackageSource, "https://www.myget.org/F/localstack-dotnet-client/api/v3/index.json"),
            new KeyValuePair<string, string>(NuGetPackageSource, "https://api.nuget.org/v3/index.json"),
            new KeyValuePair<string, string>(GitHubPackageSource, "https://nuget.pkg.github.com/localstack-dotnet/index.json"),
        ]);
        PackageSourceMap = sourceBuilder.ToImmutable();

        SolutionRoot = context.Directory("../../");
        SrcPath = SolutionRoot + context.Directory("src");
        TestsPath = SolutionRoot + context.Directory("tests");
        ArtifactOutput = SolutionRoot + context.Directory("artifacts");
        LocalStackClientFolder = SrcPath + context.Directory(LocalStackClientProjName);
        LocalStackClientExtFolder = SrcPath + context.Directory(LocalStackClientExtensionsProjName);
        SlnFilePath = SolutionRoot + context.File("LocalStack.slnx");
        LocalStackClientProjFile = LocalStackClientFolder + context.File($"{LocalStackClientProjName}.csproj");
        LocalStackClientExtProjFile = LocalStackClientExtFolder + context.File($"{LocalStackClientExtensionsProjName}.csproj");

        var packIdBuilder = ImmutableDictionary.CreateBuilder<string, FilePath>(StringComparer.Ordinal);
        packIdBuilder.AddRange(
        [
            new KeyValuePair<string, FilePath>(LocalStackClientProjName, LocalStackClientProjFile),
            new KeyValuePair<string, FilePath>(LocalStackClientExtensionsProjName, LocalStackClientExtProjFile),
        ]);
        PackageIdProjMap = packIdBuilder.ToImmutable();
    }

    public string BuildConfiguration { get; }

    public bool ForceBuild { get; }

    public bool ForceRestore { get; }

    public bool SkipFunctionalTest { get; }

    public bool SkipAuthenticatedFunctionalTest { get; }

    public string PackageVersion { get; }

    public string? ClientVersion { get; }

    public string? PackageId { get; }

    public string? PackageSecret { get; }

    public string PackageSource { get; }

    public bool UseDirectoryPropsVersion { get; }

    public string BranchName { get; }

    /// <summary>
    /// Gets the repository's default branch, whose builds are nightlies. Required whenever the package version
    /// comes from <c>Directory.Build.props</c>, so that no branch name is hard-coded in the build.
    /// </summary>
    public string? DefaultBranch { get; }

    /// <summary>
    /// Which AWS SDK versions to build and test against: <c>current</c> is pinned, <c>latest</c> floats and is for the canary only.
    /// </summary>
    public string AwsSetupTrack { get; }

    public ImmutableDictionary<string, string> PackageSourceMap { get; }

    public ImmutableDictionary<string, FilePath> PackageIdProjMap { get; }

    public ConvertableFilePath SlnFilePath { get; }

    public ConvertableDirectoryPath SolutionRoot { get; }

    public ConvertableDirectoryPath SrcPath { get; }

    public ConvertableDirectoryPath TestsPath { get; }

    public ConvertableDirectoryPath ArtifactOutput { get; }

    public ConvertableDirectoryPath LocalStackClientFolder { get; }

    public ConvertableDirectoryPath LocalStackClientExtFolder { get; }

    public ConvertableFilePath LocalStackClientProjFile { get; }

    public ConvertableFilePath LocalStackClientExtProjFile { get; }

    public string LocalStackNetFrameworkTargetFramework => _projects.GetProperty(LocalStackClientProjFile, "LocalStackNetFrameworkTargetFramework");

    /// <summary>
    /// Gets the effective package version for LocalStack.Client package.
    /// This value is cached to ensure consistency across pack and publish operations.
    /// </summary>
    public string GetClientPackageVersion()
    {
        return _clientPackageVersion ??= UseDirectoryPropsVersion
            ? CreateDevelopmentVersion("PackageMainVersion")
            : PackageVersion;
    }

    /// <summary>
    /// Gets the effective package version for LocalStack.Client.Extensions package.
    /// This value is cached to ensure consistency across pack and publish operations.
    /// </summary>
    public string GetExtensionsPackageVersion()
    {
        return _extensionsPackageVersion ??= UseDirectoryPropsVersion
            ? CreateDevelopmentVersion("PackageExtensionVersion")
            : PackageVersion;
    }

    /// <summary>
    /// Gets the effective package version for the specified package ID.
    /// This method provides a unified interface for accessing cached package versions.
    /// </summary>
    /// <param name="packageId">The package ID (LocalStack.Client or LocalStack.Client.Extensions)</param>
    /// <returns>The cached package version</returns>
    public string GetEffectivePackageVersion(string packageId)
    {
        return packageId switch
        {
            LocalStackClientProjName => GetClientPackageVersion(),
            LocalStackClientExtensionsProjName => GetExtensionsPackageVersion(),
            _ => throw new ArgumentException($"Unknown package ID: {packageId}", nameof(packageId)),
        };
    }

    public static void ValidateArgument(string argumentName, [NotNull] string? argument)
    {
        if (string.IsNullOrWhiteSpace(argument))
        {
            throw new ArgumentException($"{argumentName} can not be null or empty", argumentName);
        }
    }

    internal IEnumerable<ProjMetadata> GetProjMetadata()
    {
        DirectoryPath testsRoot = this.Directory(TestsPath);
        IEnumerable<FilePath> projects = this.GetFiles($"{testsRoot}/**/*.csproj").Where(file => file.FullPath.EndsWith("Tests.csproj", StringComparison.Ordinal));

        return [.. projects.Select(_projects.ReadTestProject)];
    }

    /// <summary>
    /// Gets the target frameworks of a package
    /// </summary>
    /// <param name="packageId">The package identifier</param>
    /// <returns>Comma-separated target frameworks</returns>
    public string GetPackageTargetFrameworks(string packageId)
    {
        if (!PackageIdProjMap.TryGetValue(packageId, out FilePath? projectFile) || projectFile == null)
        {
            throw new ArgumentException($"Unknown package ID: {packageId}", nameof(packageId));
        }

        IReadOnlyList<string> frameworks = _projects.GetTargetFrameworks(projectFile);

        return string.Join(", ", frameworks);
    }

    /// <summary>Returns the version that the project of a package declares, without the one of this run.</summary>
    internal string GetDeclaredVersion(string packageId) => _projects.GetProperty(PackageIdProjMap[packageId], "Version");

    private string CreateDevelopmentVersion(string versionProperty)
    {
        ValidateArgument("default-branch", DefaultBranch);
        // An empty branch gives the label "g", which NuGet accepts.
        ValidateArgument("branch-name", BranchName);

        string baseVersion = _projects.GetProperty(LocalStackClientProjFile, versionProperty);
        string label = DevelopmentVersion.GetLabel(BranchName, DefaultBranch);
        string commitSha = new GitCommit(this).ReadShortSha();

        return DevelopmentVersion.Create(baseVersion, label, DateTime.UtcNow, commitSha);
    }
}
