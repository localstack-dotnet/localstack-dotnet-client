using Cake.Common.Build;
using Cake.Common.Build.GitHubActions;

namespace LocalStack.Build;

[TaskName("tests"), IsDependentOn(typeof(BuildTask))]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class TestTask : FrostingTask<BuildContext>
#pragma warning restore CA1515
{
    private const string FunctionalTestsAssemblyName = "LocalStack.Client.Functional.Tests";

    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        IEnumerable<ProjMetadata> projMetadata = context.GetProjMetadata();
        string netFrameworkTargetFramework = context.LocalStackNetFrameworkTargetFramework;
        var failures = new List<string>();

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

                // One failing project must not hide what the others find.
                try
                {
                    RunTests(context, testProj, targetFramework);
                }
                catch (InvalidOperationException exception)
                {
                    ConsoleHelper.WriteError(exception.Message);
                    failures.Add(exception.Message);
                }
            }
        }

        if (failures.Count > 0)
        {
            ReportOnRunPage(context, failures);

            throw new InvalidOperationException(string.Join(System.Environment.NewLine, failures));
        }
    }

    private static void ReportOnRunPage(BuildContext context, List<string> failures)
    {
        IGitHubActionsProvider gitHub = context.GitHubActions();
        if (gitHub.IsRunningOnGitHubActions)
        {
            gitHub.Commands.SetStepSummary($"### Failed test runs\n\n{string.Join('\n', failures.Select(failure => $"- {failure}"))}\n");
        }
    }

    /// <summary>
    /// Runs one test project for one target framework and throws when it fails or leaves no result file.
    /// </summary>
    /// <remarks>
    /// Microsoft.Testing.Platform already fails an unbuilt tree, a missing assembly or a run that selects no test.
    /// The result-file check covers a run that exits 0 without writing results, so a missing file fails the task.
    /// </remarks>
    private static void RunTests(BuildContext context, ProjMetadata testProj, string targetFramework)
    {
        DotNetTestSettings settings = CreateTestSettings(context);
        settings.Framework = targetFramework;
        bool isFunctional = string.Equals(testProj.AssemblyName, FunctionalTestsAssemblyName, StringComparison.Ordinal);

        if (isFunctional && context.SkipAuthenticatedFunctionalTest)
        {
            settings.Filter = "LocalStackAuth!=Required";
            ConsoleHelper.WriteWarning("Skipping functional tests that need LOCALSTACK_AUTH_TOKEN (trait LocalStackAuth=Required)");
        }

        string resultFileName = $"{targetFramework.Replace('.', '-')}_results.trx";
        DirectoryPath resultsDirectory = context.Directory(testProj.DirectoryPath).Path.Combine("TestResults");
        FilePath resultFile = resultsDirectory.CombineWithFilePath(resultFileName);
        DeleteStaleFile(context, resultFile);

        settings.ResultsDirectory = resultsDirectory;
        settings.ArgumentCustomization = args => args.Append($"--report-xunit-trx --report-xunit-trx-filename {resultFileName}");

        FilePath? traceFile = isFunctional && context.FunctionalEgressCheck ? PrepareEgressTrace(context, settings, resultsDirectory, targetFramework) : null;

        string runName = $"{testProj.AssemblyName} ({targetFramework})";
        CakeException? testFailure = null;
        try
        {
            context.DotNetTest(testProj.CsProjPath, settings);
        }
        catch (CakeException exception)
        {
            testFailure = exception;
        }

        // Check for egress even when the traced command failed, but never announce a pass in that case.
        if (traceFile is not null)
        {
            FunctionalEgressCheck.Verify(traceFile, runName, testFailure);
        }

        if (testFailure is not null)
        {
            throw new InvalidOperationException($"dotnet test failed for {runName}: {testFailure.Message}", testFailure);
        }

        if (!context.FileExists(resultFile))
        {
            throw new InvalidOperationException($"{runName} produced no test result file at {resultFile.FullPath}, so it cannot be shown to have run.");
        }

        ConsoleHelper.WriteSuccess($"Completed {targetFramework} tests for {testProj.AssemblyName}");
    }

    /// <summary>
    /// Routes the run through strace and returns the trace file that <see cref="FunctionalEgressCheck.Verify"/> reads afterwards.
    /// </summary>
    private static FilePath PrepareEgressTrace(BuildContext context, DotNetTestSettings settings, DirectoryPath resultsDirectory, string targetFramework)
    {
        FilePath traceFile = resultsDirectory.CombineWithFilePath($"{targetFramework.Replace('.', '-')}_connect.strace");
        context.EnsureDirectoryExists(resultsDirectory);
        DeleteStaleFile(context, traceFile);

        FunctionalEgressCheck.Apply(settings, FunctionalEgressCheck.ResolveStrace(context), traceFile);
        ConsoleHelper.WriteInfo($"Egress check: tracing connect() calls of the test process tree to {traceFile.FullPath}");

        return traceFile;
    }

    // A file left by an earlier run must not stand in for this one.
    private static void DeleteStaleFile(BuildContext context, FilePath file)
    {
        if (context.FileExists(file))
        {
            context.DeleteFile(file);
        }
    }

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
