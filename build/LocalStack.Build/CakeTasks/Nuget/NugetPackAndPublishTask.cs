using LocalStack.Build.CakeTasks.Nuget.Services;

namespace LocalStack.Build;

[TaskName("nuget-pack-and-publish")]
[IsDependentOn(typeof(CheckCatalogTask))]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class NugetPackAndPublishTask : FrostingTask<BuildContext>
#pragma warning restore CA1515
{
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        BuildContext.ValidateArgument("package-id", context.PackageId);
        ConsoleHelper.WriteRule("Pack & Publish Pipeline");

        string effectiveVersion = context.EffectivePackageVersion;
        ConsoleHelper.WriteInfo($"Using consistent version: {effectiveVersion}");

        ConsoleHelper.WriteProcessing("Step 1: Creating package...");
        PackageOperations.PackSinglePackage(context, context.PackageId);

        ConsoleHelper.WriteProcessing("Step 2: Publishing package...");
        PackageOperations.PublishSinglePackage(context, context.PackageId);

        ConsoleHelper.WriteSuccess("Pack & Publish pipeline completed successfully!");
        ConsoleHelper.WriteRule();
    }
}
