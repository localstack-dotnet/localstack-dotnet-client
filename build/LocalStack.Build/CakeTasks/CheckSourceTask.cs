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
        context.DotNetToolRun("slopwatch", "analyze --fail-on warning", new DotNetToolRunSettings { WorkingDirectory = root });
    }
}
