using LocalStack.Build.CakeTasks.Nuget.Services;

namespace LocalStack.Build.CakeTasks.Nuget;

/// <summary>Packs one package, or both.</summary>
[TaskName("nuget-pack")]
[IsDependentOn(typeof(CheckCatalogTask))]
public sealed class NugetPackTask : FrostingTask<BuildContext>
{
    /// <inheritdoc />
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ConsoleHelper.WriteRule("Package Creation");

        if (string.IsNullOrEmpty(context.PackageId))
        {
            PackAllPackages(context);
        }
        else
        {
            PackageOperations.PackSinglePackage(context, context.PackageId);
        }

        ConsoleHelper.WriteRule();
    }

    private static void PackAllPackages(BuildContext context)
    {
        foreach (string packageId in context.PackageIdProjMap.Keys)
        {
            ConsoleHelper.WriteInfo($"Creating package: {packageId}");
            PackageOperations.PackSinglePackage(context, packageId);
        }
    }
}
