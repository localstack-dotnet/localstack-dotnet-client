using LocalStack.Build.CakeTasks.Nuget.Services;

namespace LocalStack.Build.CakeTasks.Nuget;

/// <summary>Refuses packed files that are not what a release asks for.</summary>
[TaskName("nuget-check-release")]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class NugetCheckReleaseTask : FrostingTask<BuildContext>
#pragma warning restore CA1515
{
    /// <inheritdoc />
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var commit = context.Argument<string>("commit");

        new ReleasePackages(context).Check(context.PackageVersion, commit);

        context.Information($"{string.Join(" and ", context.PackageIdProjMap.Keys)} {context.PackageVersion} may be published. Both were packed from {commit}.");
    }
}
