namespace LocalStack.Build;

[TaskName("tests"), IsDependentOn(typeof(BuildTask))]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class TestTask : FrostingTask<BuildContext>
#pragma warning restore CA1515
{
    private const string FunctionalTestsAssemblyName = "LocalStack.Client.Functional.Tests";

    // The 3.0 to 3.1 differential test compares two library versions on one set of AWS SDK versions. On the floating
    // canary track a difference points at AWS SDK drift, not at the library, so there it reports without failing.
    private const string CompatibilityTestsAssemblyName = "LocalStack.Client.Compatibility.Tests";

    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var settings = CreateTestSettings(context);
        IEnumerable<ProjMetadata> projMetadata = context.GetProjMetadata();
        string netFrameworkTargetFramework = context.LocalStackNetFrameworkTargetFramework;
        var missingResults = new List<string>();

        foreach (ProjMetadata testProj in projMetadata)
        {
            string targetFrameworks = string.Join(',', testProj.TargetFrameworks);

            ConsoleHelper.WriteInfo($"Target Frameworks: {targetFrameworks}");

            if (testProj.RunsAsPublishedExecutable)
            {
                ConsoleHelper.WriteWarning($"Skipping {testProj.AssemblyName}: CI publishes and runs it as a native executable");

                continue;
            }

            foreach (string targetFramework in testProj.TargetFrameworks)
            {

                if (context.SkipFunctionalTest && string.Equals(testProj.AssemblyName, FunctionalTestsAssemblyName, StringComparison.Ordinal))
                {
                    ConsoleHelper.WriteWarning("Skipping Functional Tests");

                    continue;
                }

                ConsoleHelper.WriteRule($"Running {targetFramework.ToUpper(System.Globalization.CultureInfo.CurrentCulture)} tests for {testProj.AssemblyName}");

                // The .NET 11 SDK's test platform runs .NET Framework tests on Windows only; Mono is no longer supported.
                if (string.Equals(targetFramework, netFrameworkTargetFramework, StringComparison.Ordinal) && !context.IsRunningOnWindows())
                {
                    ConsoleHelper.WriteWarning($"Skipping {targetFramework} tests for {testProj.AssemblyName}: .NET Framework tests run on Windows only");

                    continue;
                }

                if (!RunTests(context, settings, testProj, targetFramework))
                {
                    missingResults.Add($"{testProj.AssemblyName} ({targetFramework})");
                }
            }
        }

        if (missingResults.Count > 0)
        {
            throw new InvalidOperationException($"No test result file was produced, so these test runs cannot be shown to have run: {string.Join(", ", missingResults)}");
        }
    }

    /// <summary>
    /// Runs one test project for one target framework and reports whether it produced its result file.
    /// </summary>
    /// <remarks>
    /// Microsoft.Testing.Platform already fails an unbuilt tree, a missing assembly or a run that selects no test.
    /// The result-file check covers a run that exits 0 without writing results, so a missing file fails the task.
    /// </remarks>
    private static bool RunTests(BuildContext context, DotNetTestSettings settings, ProjMetadata testProj, string targetFramework)
    {
        settings.Framework = targetFramework;

        if (string.Equals(testProj.AssemblyName, FunctionalTestsAssemblyName, StringComparison.Ordinal) && context.SkipAuthenticatedFunctionalTest)
        {
            settings.Filter = "LocalStackAuth!=Required";
            ConsoleHelper.WriteWarning("Skipping functional tests that need LOCALSTACK_AUTH_TOKEN (trait LocalStackAuth=Required)");
        }
        else
        {
            settings.Filter = null;
        }

        string resultFileName = $"{targetFramework.Replace('.', '-')}_results.trx";
        DirectoryPath resultsDirectory = context.Directory(testProj.DirectoryPath).Path.Combine("TestResults");
        FilePath resultFile = resultsDirectory.CombineWithFilePath(resultFileName);

        // A result file left by an earlier run must not stand in for this one.
        if (context.FileExists(resultFile))
        {
            context.DeleteFile(resultFile);
        }

        settings.ResultsDirectory = resultsDirectory;
        settings.ArgumentCustomization = args => args.Append($"--report-xunit-trx --report-xunit-trx-filename {resultFileName}");
        try
        {
            context.DotNetTest(testProj.CsProjPath, settings);
        }
        catch (CakeException exception) when (IsInformational(context, testProj))
        {
            ConsoleHelper.WriteWarning($"{testProj.AssemblyName} ({targetFramework}) failed on the '{context.AwsSetupTrack}' AWS SDK track, where it is informational: {exception.Message}");
        }
        catch (CakeException exception)
        {
            throw new InvalidOperationException($"dotnet test failed for {testProj.AssemblyName} ({targetFramework}): {exception.Message}", exception);
        }

        if (!context.FileExists(resultFile))
        {
            ConsoleHelper.WriteError($"{testProj.AssemblyName} ({targetFramework}) produced no test result file at {resultFile.FullPath}");

            return false;
        }

        ConsoleHelper.WriteSuccess($"Completed {targetFramework} tests for {testProj.AssemblyName}");

        return true;
    }

    private static bool IsInformational(BuildContext context, ProjMetadata testProj) =>
        string.Equals(testProj.AssemblyName, CompatibilityTestsAssemblyName, StringComparison.Ordinal) &&
        string.Equals(context.AwsSetupTrack, "latest", StringComparison.Ordinal);

    private static DotNetTestSettings CreateTestSettings(BuildContext context)
    {
        return new DotNetTestSettings
        {
            // global.json selects Microsoft.Testing.Platform, whose dotnet test takes the project through --project.
            PathType = DotNetTestPathType.Project,
            NoRestore = !context.ForceRestore,
            NoBuild = !context.ForceBuild,
            Configuration = context.BuildConfiguration,
            // Must match the track the solution was built with, otherwise dotnet test re-evaluates
            // the project with a different AWSSDK.Extensions.NETCore.Setup version than was compiled.
            MSBuildSettings = new DotNetMSBuildSettings().WithProperty("AwsSetupTrack", context.AwsSetupTrack),
        };
    }
}
