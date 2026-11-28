using Cake.Common.Tools.DotNet.Tool;

[TaskName("check-source")]
public sealed class CheckSourceTask : FrostingTask<BuildContext>
{
    public override void Run(BuildContext context)
    {
        DirectoryPath root = context.MakeAbsolute(context.SolutionRoot);
        context.DotNetToolRestore(new DotNetToolRestoreSettings { WorkingDirectory = root });
        context.DotNetToolRun("slopwatch", "analyze --fail-on warning", new DotNetToolRunSettings { WorkingDirectory = root });
    }
}
