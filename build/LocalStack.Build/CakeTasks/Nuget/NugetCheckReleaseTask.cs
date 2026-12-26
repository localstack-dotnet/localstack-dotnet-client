using LocalStack.Build.CakeTasks.Nuget.Services;

namespace LocalStack.Build;

[TaskName("nuget-check-release")]
public sealed class NugetCheckReleaseTask : FrostingTask<BuildContext>
{
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var commit = context.Argument<string>("commit");

        new ReleasePackages(context).Check(context.PackageVersion, commit);

        context.Information($"{string.Join(" and ", context.PackageIdProjMap.Keys)} {context.PackageVersion} may be published. Both were packed from {commit}.");
    }
}
