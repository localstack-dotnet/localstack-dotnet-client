namespace LocalStack.Build;

/// <summary>The arguments of a run and the places of the repository, for every task.</summary>
public sealed class BuildContext : FrostingContext
{
    internal const string LocalStackClientProjName = "LocalStack.Client";
    internal const string LocalStackClientExtensionsProjName = "LocalStack.Client.Extensions";

    internal const string GitHubPackageSource = "github";
    internal const string NuGetPackageSource = "nuget";
    internal const string MyGetPackageSource = "myget";

    private readonly ProjectEvaluator _projects;

    // Kept, because a development version holds the time of day when git gives no commit.
    private string? _effectivePackageVersion;

    /// <summary>Reads the arguments of the run.</summary>
    /// <param name="context">The context that Cake gives.</param>
    public BuildContext(ICakeContext context) : base(context)
    {
        _projects = new ProjectEvaluator(context);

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

    internal string BuildConfiguration { get; }

    internal bool ForceBuild { get; }

    internal bool ForceRestore { get; }

    internal bool SkipFunctionalTest { get; }

    internal bool SkipAuthenticatedFunctionalTest { get; }

    internal string PackageVersion { get; }

    internal string? ClientVersion { get; }

    internal string? PackageId { get; }

    internal string? PackageSecret { get; }

    internal string PackageSource { get; }

    internal bool UseDirectoryPropsVersion { get; }

    internal string BranchName { get; }

    /// <summary>
    /// Gets the repository's default branch, whose builds are nightlies. Required whenever the package version
    /// comes from <c>Directory.Build.props</c>, so that no branch name is hard-coded in the build.
    /// </summary>
    internal string? DefaultBranch { get; }

    /// <summary>
    /// Which AWS SDK versions to build and test against: <c>current</c> is pinned, <c>latest</c> floats and is for the canary only.
    /// </summary>
    internal string AwsSetupTrack { get; }

    internal ImmutableDictionary<string, string> PackageSourceMap { get; }

    internal ImmutableDictionary<string, FilePath> PackageIdProjMap { get; }

    internal ConvertableFilePath SlnFilePath { get; }

    internal ConvertableDirectoryPath SolutionRoot { get; }

    internal ConvertableDirectoryPath SrcPath { get; }

    internal ConvertableDirectoryPath TestsPath { get; }

    internal ConvertableDirectoryPath ArtifactOutput { get; }

    internal ConvertableDirectoryPath LocalStackClientFolder { get; }

    internal ConvertableDirectoryPath LocalStackClientExtFolder { get; }

    internal ConvertableFilePath LocalStackClientProjFile { get; }

    internal ConvertableFilePath LocalStackClientExtProjFile { get; }

    internal string LocalStackNetFrameworkTargetFramework => _projects.GetProperty(LocalStackClientProjFile, "LocalStackNetFrameworkTargetFramework");

    /// <summary>The version that this run gives to both packages.</summary>
    internal string EffectivePackageVersion => _effectivePackageVersion ??= UseDirectoryPropsVersion ? CreateDevelopmentVersion() : PackageVersion;

    /// <summary>The version that Directory.Build.props declares for both packages.</summary>
    internal string DeclaredPackageVersion => _projects.GetProperty(LocalStackClientProjFile, "LocalStackPackagesVersion");

    internal static void ValidateArgument(string argumentName, [NotNull] string? argument)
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
    internal string GetPackageTargetFrameworks(string packageId)
    {
        if (!PackageIdProjMap.TryGetValue(packageId, out FilePath? projectFile) || projectFile == null)
        {
            throw new ArgumentException($"Unknown package ID: {packageId}", nameof(packageId));
        }

        IReadOnlyList<string> frameworks = _projects.GetTargetFrameworks(projectFile);

        return string.Join(", ", frameworks);
    }

    private string CreateDevelopmentVersion()
    {
        ValidateArgument("default-branch", DefaultBranch);
        // An empty branch gives the label "g", which NuGet accepts.
        ValidateArgument("branch-name", BranchName);

        string label = DevelopmentVersion.GetLabel(BranchName, DefaultBranch);
        string commitSha = new GitCommit(this).ReadShortSha();

        return DevelopmentVersion.Create(DeclaredPackageVersion, label, DateTime.UtcNow, commitSha);
    }
}
