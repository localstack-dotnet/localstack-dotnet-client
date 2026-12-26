using System.Threading.Tasks;
using LocalStack.Build.CakeTasks.Nuget.Services;

namespace LocalStack.Build.CakeTasks.Nuget;

/// <summary>Refuses packed files that are not what a release asks for.</summary>
[TaskName("nuget-check-release")]
public sealed class NugetCheckReleaseTask : AsyncFrostingTask<BuildContext>
{
    /// <inheritdoc />
    public override async Task RunAsync(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var commit = context.Argument<string>("commit");

        await new ReleasePackages(context).CheckAsync(context.PackageVersion, commit).ConfigureAwait(false);

        context.Information($"{string.Join(" and ", context.PackageIdProjMap.Keys)} {context.PackageVersion} may be published. Both were packed from {commit}.");
    }
}
