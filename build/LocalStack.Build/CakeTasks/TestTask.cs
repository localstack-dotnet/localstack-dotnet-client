using Cake.Common.Build;
using Cake.Common.Build.GitHubActions;
using System.Globalization;

namespace LocalStack.Build;

[TaskName("tests"), IsDependentOn(typeof(BuildTask))]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class TestTask : FrostingTask<BuildContext>
#pragma warning restore CA1515
{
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
                if (context.SkipFunctionalTest && testProj.IsFunctional)
                {
                    ConsoleHelper.WriteWarning("Skipping Functional Tests");

                    continue;
                }

                ConsoleHelper.WriteRule($"Running {targetFramework.ToUpper(CultureInfo.InvariantCulture)} tests for {testProj.AssemblyName}");

                // The .NET 11 SDK's test platform runs .NET Framework tests on Windows only; Mono is no longer supported.
                if (string.Equals(targetFramework, netFrameworkTargetFramework, StringComparison.Ordinal) && !context.IsRunningOnWindows())
                {
                    ConsoleHelper.WriteWarning($"Skipping {targetFramework} tests for {testProj.AssemblyName}: .NET Framework tests run on Windows only");

                    continue;
                }

                // One failing project must not hide what the others find.
                try
                {
                    new TestRun(context, testProj, targetFramework).Complete();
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

            throw new InvalidOperationException(string.Join(Environment.NewLine, failures));
        }
    }

    private static void ReportOnRunPage(BuildContext context, List<string> failures)
    {
        IGitHubActionsProvider gitHub = context.GitHubActions();

        if (gitHub.IsRunningOnGitHubActions)
        {
            string list = string.Join('\n', failures.Select(failure => $"- {failure}"));
            gitHub.Commands.SetStepSummary($"### Failed test runs\n\n{list}\n");
        }
    }
}
