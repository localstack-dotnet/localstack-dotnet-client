using Cake.Common.Tools.DotNet.Format;

namespace LocalStack.Build.CakeTasks;

[TaskName("check-format")]
public sealed class CheckFormatTask : FrostingTask<BuildContext>
{
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var solution = context.SlnFilePath;
        context.DotNetRestore(solution);

        var settings = new DotNetFormatSettings { NoRestore = true, VerifyNoChanges = true };
        context.DotNetFormatWhitespace(solution, settings);

        // Some code style rules never run in a build; this pass is the only check of those.
        settings.Severity = DotNetFormatSeverity.Warning;
        context.DotNetFormatStyle(solution, settings);
    }
}
