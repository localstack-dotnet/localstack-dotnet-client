using LocalStack.Build.CakeTasks.Nuget.Services;

namespace LocalStack.Build.CakeTasks.Nuget;

/// <summary>Packs one package and publishes it.</summary>
[TaskName("nuget-pack-and-publish")]
[IsDependentOn(typeof(CheckCatalogTask))]
public sealed class NugetPackAndPublishTask : FrostingTask<BuildContext>
{
    /// <inheritdoc />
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
