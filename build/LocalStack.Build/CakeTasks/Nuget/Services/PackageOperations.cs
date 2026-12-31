using Cake.Common.Build;

namespace LocalStack.Build.CakeTasks.Nuget.Services;

/// <summary>
/// Packs and publishes one package, for the NuGet tasks.
/// </summary>
internal static partial class PackageOperations
{
    // Keeps a limit: the version comes from the command line, and the repeated last group doubles the time with each dot or hyphen when the match fails.
    [GeneratedRegex(@"^(\d+)\.(\d+)\.(\d+)([\.\-].*)*$", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 5000)]
    private static partial Regex PackageVersionPattern { get; }

    /// <summary>
    /// Validates, packs and reports one package
    /// </summary>
    /// <param name="context">The build context</param>
    /// <param name="packageId">The package identifier</param>
    public static void PackSinglePackage(BuildContext context, string packageId)
    {
        var effectiveVersion = context.EffectivePackageVersion;
        var packageTargetFrameworks = context.GetPackageTargetFrameworks(packageId);

        ConsoleHelper.WritePackageInfoTable(packageId, effectiveVersion, packageTargetFrameworks, context.BuildConfiguration, context.PackageSource);

        ValidatePackInputs(context, packageId, effectiveVersion);

        ConsoleHelper.WithProgress($"Creating {packageId} package", _ => CreatePackage(context, packageId, effectiveVersion));

        ConsoleHelper.WriteSuccess($"Successfully created {packageId} v{effectiveVersion}");
        ConsoleHelper.WriteInfo($"Package location: {context.ArtifactOutput}");

        if (string.Equals(packageId, BuildContext.LocalStackClientProjName, StringComparison.Ordinal))
        {
            OutputVersionToGitHubActions(context, effectiveVersion);
        }
    }

    /// <summary>
    /// Validates, publishes and reports one package
    /// </summary>
    /// <param name="context">The build context</param>
    /// <param name="packageId">The package identifier</param>
    public static void PublishSinglePackage(BuildContext context, string packageId)
    {
        var effectiveVersion = context.EffectivePackageVersion;
        var packageTargetFrameworks = context.GetPackageTargetFrameworks(packageId);

        ValidatePublishInputs(context, packageId);

        if (context.UseDirectoryPropsVersion)
        {
            ConsoleHelper.WriteInfo($"Using dynamic version: {effectiveVersion}");
        }
        else
        {
            ConsoleHelper.WriteInfo($"Using version: {effectiveVersion}");
        }

        ConsoleHelper.WritePackageInfoTable(packageId, effectiveVersion, packageTargetFrameworks, context.BuildConfiguration, context.PackageSource);

        ConsoleHelper.WithProgress("Publishing package", _ => PublishPackage(context, packageId, effectiveVersion));

        var downloadUrl = GetDownloadUrl(context.PackageSource, packageId, effectiveVersion);
        ConsoleHelper.WritePublicationSummary(packageId, effectiveVersion, context.PackageSource, downloadUrl);
    }

    public static string GetDownloadUrl(string packageSource, string packageId, string version)
    {
        return packageSource switch
        {
            BuildContext.GitHubPackageSource => $"https://github.com/localstack-dotnet/localstack-dotnet-client/packages/nuget/{packageId}",
            BuildContext.NuGetPackageSource => $"https://www.nuget.org/packages/{packageId}/{version}",
            BuildContext.MyGetPackageSource => $"https://www.myget.org/packages/{packageId}/{version}",
            _ => "Unknown package source",
        };
    }

    #region Private Implementation Details

    private static void CreatePackage(BuildContext context, string packageId, string version)
    {
        context.EnsureDirectoryExists(context.ArtifactOutput);

        if (!context.PackageIdProjMap.TryGetValue(packageId, out var packageCsProj) || packageCsProj == null)
        {
            throw new ArgumentException($"Unknown package ID: {packageId}", nameof(packageId));
        }

        var settings = new DotNetPackSettings
        {
            Configuration = context.BuildConfiguration,
            OutputDirectory = context.ArtifactOutput,
            NoBuild = false,
            NoRestore = false,
            MSBuildSettings = new DotNetMSBuildSettings(),
        };

        settings.MSBuildSettings.SetVersion(version);
        context.DotNetPack(packageCsProj.FullPath, settings);
    }

    private static void PublishPackage(BuildContext context, string packageId, string version)
    {
        var packageFile = context.ArtifactOutput + context.File($"{packageId}.{version}.nupkg");

        if (!context.FileExists(packageFile))
        {
            throw new FileNotFoundException($"The specified {packageFile.Path} package file does not exist", packageFile.Path.FullPath);
        }

        var packageSecret = context.PackageSecret;
        var packageSource = context.PackageSourceMap[context.PackageSource];

        ConsoleHelper.WriteUpload($"Publishing {packageId} to {context.PackageSource}...");

        context.DotNetNuGetPush(packageFile.Path.FullPath, new DotNetNuGetPushSettings()
        {
            ApiKey = packageSecret,
            Source = packageSource,
        });

        ConsoleHelper.WriteSuccess($"Successfully published {packageId} v{version}");
    }

    private static void ValidatePackInputs(BuildContext context, string packageId, string effectiveVersion)
    {
        BuildContext.ValidateArgument("package-id", packageId);
        BuildContext.ValidateArgument("package-source", context.PackageSource);

        if (context.UseDirectoryPropsVersion)
        {
            ConsoleHelper.WriteInfo("Using dynamic version generation from Directory.Build.props");
            return;
        }

        ValidatePackageVersion(context, packageId, effectiveVersion);
    }

    private static void ValidatePublishInputs(BuildContext context, string packageId)
    {
        BuildContext.ValidateArgument("package-id", packageId);
        BuildContext.ValidateArgument("package-secret", context.PackageSecret);
        BuildContext.ValidateArgument("package-source", context.PackageSource);

        if (!context.UseDirectoryPropsVersion)
        {
            BuildContext.ValidateArgument("package-version", context.PackageVersion);
        }
    }

    private static void ValidatePackageVersion(BuildContext context, string packageId, string version)
    {
        var match = PackageVersionPattern.Match(version);

        if (!match.Success)
        {
            throw new FormatException($"Invalid version: {version}");
        }

        if (string.Equals(context.PackageSource, BuildContext.GitHubPackageSource, StringComparison.Ordinal))
        {
            ConsoleHelper.WriteInfo("Skipping version validation for GitHub Packages source");
            return;
        }

        try
        {
            var packageSource = context.PackageSourceMap[context.PackageSource];
            var nuGetListSettings = new NuGetListSettings { AllVersions = false, Source = [packageSource] };
            var nuGetListItem = context.NuGetList(packageId, nuGetListSettings).Single(item => string.Equals(item.Name, packageId, StringComparison.Ordinal));
            var latestPackVersionStr = nuGetListItem.Version;

            var packageVersion = Version.Parse(version);
            var latestPackVersion = Version.Parse(latestPackVersionStr);

            if (packageVersion <= latestPackVersion)
            {
                ConsoleHelper.WriteWarning($"Could not validate version against existing packages: The new package version {version} should be greater than the latest package version {latestPackVersionStr}");
                return;
            }

            ConsoleHelper.WriteSuccess($"Version validation passed: {version} > {latestPackVersionStr}");
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            ConsoleHelper.WriteWarning($"Could not validate version against existing packages: {ex.Message}");
        }
    }

    /// <summary>Gives the later steps of a GitHub Actions job the version.</summary>
    private static void OutputVersionToGitHubActions(BuildContext context, string version)
    {
        var gitHub = context.GitHubActions();

        if (gitHub.IsRunningOnGitHubActions)
        {
            gitHub.Commands.SetOutputParameter("client-version", version);
            ConsoleHelper.WriteInfo($"📤 GitHub Actions Output: client-version={version}");
        }
    }

    #endregion
}
