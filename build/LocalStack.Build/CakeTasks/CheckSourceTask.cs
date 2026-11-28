using Cake.Common.Tools.DotNet.Tool;

namespace LocalStack.Build;

[TaskName("check-source")]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class CheckSourceTask : FrostingTask<BuildContext>
#pragma warning restore CA1515
{
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        DirectoryPath root = context.MakeAbsolute(context.SolutionRoot);
        context.DotNetToolRestore(new DotNetToolRestoreSettings { WorkingDirectory = root });
        // CI restores third-party packages under the checkout; scan repository source, not those packages or build outputs.
        context.DotNetToolRun("slopwatch", "analyze --fail-on warning --exclude .nuget/**,artifacts/**,**/bin/**,**/obj/**,**/.vs/**,**/.git/**",
                              new DotNetToolRunSettings { WorkingDirectory = root });
    }
}
