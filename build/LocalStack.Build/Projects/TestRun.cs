namespace LocalStack.Build.Projects;

/// <summary>One test project on one target framework.</summary>
internal sealed class TestRun(BuildContext context, ProjMetadata project, string targetFramework)
{
    /// <summary>Runs the tests, and throws when one fails or the run leaves no result file.</summary>
    /// <remarks>
    /// Microsoft.Testing.Platform already fails an unbuilt tree, a missing assembly or a run that selects no test. The result file covers a run
    /// that exits 0 and wrote no results.
    /// </remarks>
    public void Complete()
    {
        var name = $"{project.AssemblyName} ({targetFramework})";
        var resultFileName = $"{targetFramework.Replace('.', '-')}_results.trx";
        DirectoryPath resultsDirectory = project.CsProjPath.GetDirectory().Combine("TestResults");
        FilePath resultFile = resultsDirectory.CombineWithFilePath(resultFileName);

        // A file of an earlier run must not stand in for this one.
        if (context.FileExists(resultFile))
        {
            context.DeleteFile(resultFile);
        }

        DotNetTestSettings settings = CreateSettings();
        settings.ResultsDirectory = resultsDirectory;
        settings.ArgumentCustomization = args => args.Append($"--report-xunit-trx --report-xunit-trx-filename {resultFileName}");

        try
        {
            context.DotNetTest(project.CsProjPath.FullPath, settings);
        }
        catch (CakeException exception)
        {
            throw new InvalidOperationException($"dotnet test failed for {name}: {exception.Message}", exception);
        }

        if (!context.FileExists(resultFile))
        {
            throw new InvalidOperationException($"{name} produced no test result file at {resultFile}, so it cannot be shown to have run.");
        }

        ConsoleHelper.WriteSuccess($"Completed {targetFramework} tests for {project.AssemblyName}");
    }

    private DotNetTestSettings CreateSettings()
    {
        var settings = new DotNetTestSettings
        {
            // global.json selects Microsoft.Testing.Platform, whose dotnet test takes the project through --project.
            PathType = DotNetTestPathType.Project,
            Framework = targetFramework,
            NoRestore = !context.ForceRestore,
            NoBuild = !context.ForceBuild,
            Configuration = context.BuildConfiguration,
            // Must match the track the solution was built with, otherwise dotnet test re-evaluates
            // the project with a different AWSSDK.Extensions.NETCore.Setup version than was compiled.
            MSBuildSettings = new DotNetMSBuildSettings().WithProperty("AwsSetupTrack", context.AwsSetupTrack),
        };

        if (project.IsFunctional && context.SkipAuthenticatedFunctionalTest)
        {
            settings.Filter = "LocalStackAuth!=Required";
            ConsoleHelper.WriteWarning("Skipping functional tests that need LOCALSTACK_AUTH_TOKEN (trait LocalStackAuth=Required)");
        }

        return settings;
    }
}
