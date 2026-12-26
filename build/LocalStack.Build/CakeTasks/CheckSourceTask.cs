using Cake.Common.Tools.DotNet.Format;
using Cake.Common.Tools.DotNet.Tool;

namespace LocalStack.Build.CakeTasks;

/// <summary>Fails when the source hides a problem, such as an empty catch block, or is not formatted as <c>.editorconfig</c> asks.</summary>
[TaskName("check-source")]
public sealed class CheckSourceTask : FrostingTask<BuildContext>
{
    /// <inheritdoc />
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var root = context.MakeAbsolute(context.SolutionRoot);
        context.DotNetToolRestore(new DotNetToolRestoreSettings { WorkingDirectory = root });
        // CI restores third-party packages under the checkout; scan repository source, not those packages or build outputs.
        context.DotNetToolRun("slopwatch", "analyze --fail-on warning --exclude .nuget/**,artifacts/**,**/bin/**,**/obj/**,**/.vs/**,**/.git/**",
                              new DotNetToolRunSettings { WorkingDirectory = root });

        var solution = context.MakeAbsolute(context.SlnFilePath).FullPath;
        context.DotNetFormatWhitespace(solution, new DotNetFormatSettings { VerifyNoChanges = true, NoRestore = true });
        context.DotNetFormatStyle(solution, new DotNetFormatSettings { VerifyNoChanges = true, NoRestore = true, Severity = DotNetFormatSeverity.Warning });
    }
}
