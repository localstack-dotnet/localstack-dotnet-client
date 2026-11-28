using LocalStack.Build.CakeTasks.Nuget.Services;

namespace LocalStack.Build;

[TaskName("nuget-push")]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class NugetPushTask : FrostingTask<BuildContext>
#pragma warning restore CA1515
{
    public override void Run(BuildContext context)
    {
        ConsoleHelper.WriteRule("Package Publishing");

        PackageOperations.PublishSinglePackage(context, context.PackageId);

        ConsoleHelper.WriteRule();
    }
}
