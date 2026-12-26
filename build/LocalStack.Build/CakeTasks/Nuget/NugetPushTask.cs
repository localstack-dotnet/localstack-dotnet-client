using LocalStack.Build.CakeTasks.Nuget.Services;

namespace LocalStack.Build.CakeTasks.Nuget;

/// <summary>Publishes one package that is packed already.</summary>
[TaskName("nuget-push")]
public sealed class NugetPushTask : FrostingTask<BuildContext>
{
    /// <inheritdoc />
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        BuildContext.ValidateArgument("package-id", context.PackageId);
        ConsoleHelper.WriteRule("Package Publishing");

        PackageOperations.PublishSinglePackage(context, context.PackageId);

        ConsoleHelper.WriteRule();
    }
}
