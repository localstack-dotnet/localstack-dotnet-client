using LocalStack.Build.CakeTasks.Nuget.Services;

namespace LocalStack.Build;

[TaskName("nuget-pack")]
[IsDependentOn(typeof(CheckCatalogTask))]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class NugetPackTask : FrostingTask<BuildContext>
#pragma warning restore CA1515
{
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
