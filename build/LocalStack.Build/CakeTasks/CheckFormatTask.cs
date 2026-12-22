using Cake.Common.Tools.DotNet.Format;

namespace LocalStack.Build;

[TaskName("check-format")]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class CheckFormatTask : FrostingTask<BuildContext>
#pragma warning restore CA1515
{
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        string solution = context.SlnFilePath;
        context.DotNetRestore(solution);

        var settings = new DotNetFormatSettings { NoRestore = true, VerifyNoChanges = true };
        context.DotNetFormatWhitespace(solution, settings);

        // Some code style rules never run in a build; this pass is the only check of those.
        settings.Severity = DotNetFormatSeverity.Warning;
        context.DotNetFormatStyle(solution, settings);
    }
}
