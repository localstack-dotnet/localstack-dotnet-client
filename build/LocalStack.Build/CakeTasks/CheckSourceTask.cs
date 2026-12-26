using Cake.Common.Tools.DotNet.Tool;

namespace LocalStack.Build.CakeTasks;

/// <summary>Fails when the source has something that hides a problem, such as an empty catch block.</summary>
[TaskName("check-source")]
public sealed class CheckSourceTask : FrostingTask<BuildContext>
{
    /// <inheritdoc />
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
