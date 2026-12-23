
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

    /// <summary>
    /// Branches under this prefix are release integration branches; their builds are previews of the next release.
    /// </summary>
    public const string ReleaseBranchPrefix = "release/";

    // Cached package versions to ensure consistency across pack/publish operations
    private string? _clientPackageVersion;
    private string? _extensionsPackageVersion;

    public BuildContext(ICakeContext context) : base(context)
    {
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
        FunctionalEgressCheck = context.Argument("functional-egress-check", defaultValue: false);

        // New version generation arguments
        UseDirectoryPropsVersion = context.Argument("use-directory-props-version", defaultValue: false);
        BranchName = context.Argument("branch-name", string.Empty);
        DefaultBranch = context.Argument<string?>("default-branch", null);

        // Which AWS SDK versions to build/test against: 'current' (pinned) or 'latest' (floating, canary only).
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
        BuildPath = SolutionRoot + context.Directory("build");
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

    /// <summary>
    /// Gets whether the functional test runs are traced with strace and fail on any connection outside loopback (Linux only).
    /// </summary>
    public bool FunctionalEgressCheck { get; }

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
    /// Which AWSSDK.Extensions.NETCore.Setup constructor shape to build and test against
    /// (current = post-4.0.4, legacy = pre-4.0.4, latest = floating canary).
    /// </summary>
    public string AwsSetupTrack { get; }

    public ImmutableDictionary<string, string> PackageSourceMap { get; }

    public ImmutableDictionary<string, FilePath> PackageIdProjMap { get; }

    public ConvertableFilePath SlnFilePath { get; }

    public ConvertableDirectoryPath SolutionRoot { get; }

    public ConvertableDirectoryPath SrcPath { get; }

    public ConvertableDirectoryPath TestsPath { get; }

    public ConvertableDirectoryPath BuildPath { get; }

    public ConvertableDirectoryPath ArtifactOutput { get; }

    public ConvertableDirectoryPath LocalStackClientFolder { get; }

    public ConvertableDirectoryPath LocalStackClientExtFolder { get; }

    public ConvertableFilePath LocalStackClientProjFile { get; }

    public ConvertableFilePath LocalStackClientExtProjFile { get; }

    public string LocalStackNetFrameworkTargetFramework =>
        GetProjectProperties(LocalStackClientProjFile.ToString(), NetFrameworkTargetFrameworkProperty)[NetFrameworkTargetFrameworkProperty];

    /// <summary>
    /// Gets the published version that package validation compares each package with.
    /// </summary>
    public string PackageValidationBaselineVersion =>
        GetProjectProperties(LocalStackClientProjFile.ToString(), PackageValidationBaselineVersionProperty)[PackageValidationBaselineVersionProperty];

    /// <summary>
    /// Gets the effective package version for LocalStack.Client package.
    /// This value is cached to ensure consistency across pack and publish operations.
    /// </summary>
    public string GetClientPackageVersion()
    {
        return _clientPackageVersion ??= UseDirectoryPropsVersion
            ? GetDynamicVersionFromProps("PackageMainVersion")
            : PackageVersion;
    }

    /// <summary>
    /// Gets the effective package version for LocalStack.Client.Extensions package.
    /// This value is cached to ensure consistency across pack and publish operations.
    /// </summary>
    public string GetExtensionsPackageVersion()
    {
        return _extensionsPackageVersion ??= UseDirectoryPropsVersion
            ? GetDynamicVersionFromProps("PackageExtensionVersion")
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
        List<FilePath> csProjFile = [.. this.GetFiles($"{testsRoot}/**/*.csproj").Where(fp => fp.FullPath.EndsWith("Tests.csproj", StringComparison.InvariantCulture))];

        var projMetadata = new List<ProjMetadata>();

        foreach (FilePath csProj in csProjFile)
        {
            string csProjPath = csProj.FullPath;

            Dictionary<string, string> properties = GetProjectProperties(csProjPath, TargetFrameworksProperty, TargetFrameworkProperty, RunsAsPublishedExecutableProperty);
            IEnumerable<string> targetFrameworks = SplitTargetFrameworks(properties);
            string directoryPath = csProj.GetDirectory().FullPath;
            string assemblyName = GetAssemblyName(csProjPath);
            bool runsAsPublishedExecutable = string.Equals(properties[RunsAsPublishedExecutableProperty], "true", StringComparison.OrdinalIgnoreCase);

            var testProjMetadata = new ProjMetadata(directoryPath, csProjPath, targetFrameworks, assemblyName, runsAsPublishedExecutable);
            projMetadata.Add(testProjMetadata);
        }

        return projMetadata;
    }

    public void InstallMonoOnLinux()
    {
        int result = this.StartProcess("mono", new ProcessSettings
        {
            Arguments = "--version",
            RedirectStandardOutput = true,
            NoWorkingDirectory = true,
        });

        if (result == 0)
        {
            this.Information("✅ Mono is already installed. Skipping installation.");
            return;
        }

        this.Information("Mono not found. Starting installation on Linux for .NET Framework test platform support...");

        // Add Mono repository key
        int exitCode1 = this.StartProcess("sudo", new ProcessSettings
        {
            Arguments = "apt-key adv --keyserver hkp://keyserver.ubuntu.com:80 --recv-keys 3FA7E0328081BFF6A14DA29AA6A19B38D3D831EF",
        });

        if (exitCode1 != 0)
        {
            this.Warning($"⚠️ Failed to add Mono repository key (exit code: {exitCode1})");
            return;
        }

        // Add Mono repository
        int exitCode2 = this.StartProcess("bash", new ProcessSettings
        {
            Arguments = "-c \"echo 'deb https://download.mono-project.com/repo/ubuntu focal main' | sudo tee /etc/apt/sources.list.d/mono-official-stable.list\"",
        });

        if (exitCode2 != 0)
        {
            this.Warning($"⚠️ Failed to add Mono repository (exit code: {exitCode2})");
            return;
        }

        // Update package list
        int exitCode3 = this.StartProcess("sudo", new ProcessSettings { Arguments = "apt update" });

        if (exitCode3 != 0)
        {
            this.Warning($"⚠️ Failed to update package list (exit code: {exitCode3})");
            return;
        }

        // Install Mono
        int exitCode4 = this.StartProcess("sudo", new ProcessSettings { Arguments = "apt install -y mono-complete" });

        if (exitCode4 != 0)
        {
            this.Warning($"⚠️ Failed to install Mono (exit code: {exitCode4})");
            this.Warning("This may cause .NET Framework tests to fail on Linux");
            return;
        }

        this.Information("✅ Mono installation completed successfully");
    }

    /// <summary>
    /// Gets the target frameworks for a specific package using the existing proven method
    /// </summary>
    /// <param name="packageId">The package identifier</param>
    /// <returns>Comma-separated target frameworks</returns>
    public string GetPackageTargetFrameworks(string packageId)
    {
        if (!PackageIdProjMap.TryGetValue(packageId, out FilePath? projectFile) || projectFile == null)
        {
            throw new ArgumentException($"Unknown package ID: {packageId}", nameof(packageId));
        }

        string[] frameworks = GetProjectTargetFrameworks(projectFile.FullPath);
        return string.Join(", ", frameworks);
    }

    /// <summary>
    /// Generates dynamic version from Directory.Build.props with build metadata
    /// </summary>
    /// <param name="versionPropertyName">The property name to extract (PackageMainVersion or PackageExtensionVersion)</param>
    /// <returns>Version with build metadata (e.g., 2.0.0-preview1.20240715.a1b2c3d)</returns>
    private string GetDynamicVersionFromProps(string versionPropertyName)
    {
        if (string.IsNullOrWhiteSpace(DefaultBranch))
        {
            throw new InvalidOperationException("--default-branch is required with --use-directory-props-version");
        }

        // An empty branch sanitises to the label "g", which NuGet accepts, so the backstop below would not catch it.
        if (string.IsNullOrWhiteSpace(BranchName))
        {
            throw new InvalidOperationException("--branch-name is required with --use-directory-props-version");
        }

        // Extract base version from Directory.Build.props
        FilePath propsFile = this.File("../../Directory.Build.props");
        string content = File.ReadAllText(propsFile.FullPath, Encoding.UTF8);

        string startElement = $"<{versionPropertyName}>";
        string endElement = $"</{versionPropertyName}>";

        int startIndex = content.IndexOf(startElement, StringComparison.Ordinal) + startElement.Length;
        int endIndex = content.IndexOf(endElement, startIndex, StringComparison.Ordinal);

        if (startIndex < startElement.Length || endIndex < 0)
        {
            throw new InvalidOperationException($"Could not find {versionPropertyName} in Directory.Build.props");
        }

        string baseVersion = content[startIndex..endIndex];

        if (!NuGetVersion.TryParse(baseVersion, out NuGetVersion? _))
        {
            throw new InvalidOperationException($"<{versionPropertyName}> in Directory.Build.props is not a valid NuGet version: '{baseVersion}'.");
        }

        // Generate build metadata
        string buildDate = DateTime.UtcNow.ToString("yyyyMMdd", System.Globalization.CultureInfo.InvariantCulture);
        string commitSha = GetGitCommitSha();

        // Release integration branches: 3.1.0-preview.20261130.sha
        // Default branch nightlies:      3.1.0-nightly.20261130.sha
        // Other branches:                3.1.0-feature-name.20261130.sha
        string label = GetPreReleaseLabel(BranchName, DefaultBranch);
        string version = $"{baseVersion}-{label}.{buildDate}.{commitSha}";

        // Backstop: NuGet is the consumer of this string, so let it be the judge. A version that only
        // fails at `dotnet pack` time - as the leading-zero timestamp did - should fail here instead,
        // with the offending value in the message.
        if (!NuGetVersion.TryParse(version, out NuGetVersion? _))
        {
            throw new InvalidOperationException(
                $"Generated package version '{version}' is not a valid NuGet version " +
                $"(base '{baseVersion}', branch '{BranchName}', build date '{buildDate}', commit '{commitSha}').");
        }

        return version;
    }

    /// <summary>
    /// Selects the pre-release label: <c>preview</c> for a release integration branch, <c>nightly</c> for the
    /// default branch, and the sanitised branch name for any other branch.
    /// </summary>
    private static string GetPreReleaseLabel(string branchName, string defaultBranch)
    {
        if (branchName.StartsWith(ReleaseBranchPrefix, StringComparison.Ordinal))
        {
            return "preview";
        }

        return string.Equals(branchName, defaultBranch, StringComparison.Ordinal) ? "nightly" : ToPreReleaseIdentifier(branchName);
    }

    /// <summary>
    /// Gets the short git commit SHA for version metadata
    /// </summary>
    /// <returns>Short commit SHA or timestamp fallback</returns>
    // slopwatch-ignore: SW002 Developer and CI Git installations have different paths; the build uses the git executable selected by the runner.
    [SuppressMessage("Security", "S4036:Use an absolute path for this command",
                     Justification = "Build tooling deliberately resolves git from PATH; the absolute location differs per developer machine and CI image.")]
    private string GetGitCommitSha()
    {
        try
        {
            // Cake's StartProcess returned exit code 0 but an empty stdout here, so every build fell through
            // to the timestamp and no published package ever carried its commit SHA. Reading the process
            // directly keeps the capture explicit and independent of Cake's redirection behaviour.
            var startInfo = new System.Diagnostics.ProcessStartInfo("git", "rev-parse --short HEAD")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            using System.Diagnostics.Process? process = System.Diagnostics.Process.Start(startInfo);

            if (process != null)
            {
                string commitSha = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();

                if (process.ExitCode == 0 && !string.IsNullOrEmpty(commitSha))
                {
                    return ToPreReleaseIdentifier(commitSha);
                }

                this.Warning($"'git rev-parse --short HEAD' exited with code {process.ExitCode} and no usable output; " +
                             "the package version will carry a timestamp instead of the commit SHA.");
            }
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            this.Warning($"Failed to get git commit SHA: {ex.Message}");
        }

        // Fallback to timestamp-based identifier
        return ToPreReleaseIdentifier(DateTime.UtcNow.ToString("HHmmss", System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Makes an arbitrary string safe to use as a single pre-release identifier.
    /// </summary>
    /// <remarks>
    /// Pre-release identifiers are limited to <c>[0-9A-Za-z-]</c>, and SemVer 2.0.0 additionally forbids a
    /// leading zero on a purely numeric one. The timestamp fallback produces exactly that for any build before
    /// 10:00 UTC - "075853" - which made `dotnet pack` fail depending purely on the time of day; an all-digit
    /// git short SHA can hit the same trap. Rather than reimplement the rule, we ask NuGet - the library that
    /// decides whether the package is publishable - and only prefix when it objects.
    /// </remarks>
    private static string ToPreReleaseIdentifier(string identifier)
    {
        var builder = new StringBuilder(identifier.Length);

        foreach (char character in identifier)
        {
            builder.Append(char.IsAsciiLetterOrDigit(character) || character == '-' ? character : '-');
        }

        string sanitised = builder.ToString();

        return NuGetVersion.TryParse($"0.0.0-{sanitised}", out NuGetVersion? _) ? sanitised : $"g{sanitised}";
    }

    // Test projects that set this property are published and run as native executables by CI, not by 'dotnet test'.
    private const string RunsAsPublishedExecutableProperty = "LocalStackTestRunsAsPublishedExecutable";
    private const string TargetFrameworksProperty = "TargetFrameworks";
    private const string TargetFrameworkProperty = "TargetFramework";
    private const string NetFrameworkTargetFrameworkProperty = "LocalStackNetFrameworkTargetFramework";
    private const string PackageValidationBaselineVersionProperty = "LocalStackPackageValidationBaselineVersion";

    private static string[] GetProjectTargetFrameworks(string csprojPath) =>
        SplitTargetFrameworks(GetProjectProperties(csprojPath, TargetFrameworksProperty, TargetFrameworkProperty));

    private static string[] SplitTargetFrameworks(Dictionary<string, string> properties)
    {
        string frameworks = string.IsNullOrWhiteSpace(properties[TargetFrameworksProperty]) ? properties[TargetFrameworkProperty] : properties[TargetFrameworksProperty];

        return frameworks.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    // Asks MSBuild for evaluated property values, so values built from Directory.Build.props properties resolve.
    private static Dictionary<string, string> GetProjectProperties(string csprojPath, params string[] propertyNames)
    {
        string dotnetHost = System.Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ??
                            throw new InvalidOperationException("DOTNET_HOST_PATH is not set; run the build through the dotnet CLI.");

        var startInfo = new System.Diagnostics.ProcessStartInfo(dotnetHost)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        startInfo.ArgumentList.Add("msbuild");
        startInfo.ArgumentList.Add(csprojPath);

        foreach (string propertyName in propertyNames)
        {
            startInfo.ArgumentList.Add($"-getProperty:{propertyName}");
        }

        using System.Diagnostics.Process process = System.Diagnostics.Process.Start(startInfo) ??
                                                   throw new InvalidOperationException($"Could not start '{dotnetHost} msbuild'.");
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        process.WaitForExit();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"'dotnet msbuild {csprojPath}' exited with code {process.ExitCode}: {output}{error}");
        }

        // With one property MSBuild prints the bare value; with several it prints JSON.
        if (propertyNames.Length == 1)
        {
            return new Dictionary<string, string>(StringComparer.Ordinal) { [propertyNames[0]] = output.Trim() };
        }

        using var document = System.Text.Json.JsonDocument.Parse(output);
        System.Text.Json.JsonElement properties = document.RootElement.GetProperty("Properties");

        return propertyNames.ToDictionary(name => name, name => properties.GetProperty(name).GetString() ?? string.Empty, StringComparer.Ordinal);
    }

    private string GetAssemblyName(string csprojPath)
    {
        FilePath file = this.File(csprojPath);
        string project = File.ReadAllText(file.FullPath, Encoding.UTF8);

        bool assemblyNameElementExists = project.Contains("<AssemblyName>", StringComparison.Ordinal);

        string assemblyName;

        if (assemblyNameElementExists)
        {
            int startIndex = project.IndexOf("<AssemblyName>", StringComparison.Ordinal) + "<AssemblyName>".Length;
            int endIndex = project.IndexOf("</AssemblyName>", startIndex, StringComparison.Ordinal);

            assemblyName = project[startIndex..endIndex];
        }
        else
        {
            int startIndex = csprojPath.LastIndexOf('/') + 1;
            int endIndex = csprojPath.IndexOf(".csproj", startIndex, StringComparison.Ordinal);

            assemblyName = csprojPath[startIndex..endIndex];
        }

        return assemblyName;
    }
}
