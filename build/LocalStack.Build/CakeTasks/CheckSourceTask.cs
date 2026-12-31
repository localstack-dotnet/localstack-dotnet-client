using Cake.Common.Tools.DotNet.Format;
using Cake.Common.Tools.DotNet.Tool;
using LocalStack.Build.SourceRules;

namespace LocalStack.Build.CakeTasks;

/// <summary>Fails when the source hides a problem, breaks a source rule or is not formatted as <c>.editorconfig</c> asks.</summary>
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

        var violations = new SourceCheck(context).Find();

        if (violations.Count > 0)
        {
            throw new CakeException($"The source breaks {violations.Count} rule(s):\n{string.Join('\n', violations)}");
        }

        var solution = context.MakeAbsolute(context.SlnFilePath).FullPath;
        context.DotNetFormatWhitespace(solution, new DotNetFormatSettings { VerifyNoChanges = true, NoRestore = true });
        context.DotNetFormatStyle(solution, new DotNetFormatSettings { VerifyNoChanges = true, NoRestore = true, Severity = DotNetFormatSeverity.Warning });
        // The package consumer stands outside the solution, so its files are read as a folder.
        var consumer = root.Combine("tests/LocalStack.Client.PackageConsumer.Tests").FullPath;
        context.DotNetFormatWhitespace(consumer, new DotNetFormatSettings { VerifyNoChanges = true, ArgumentCustomization = arguments => arguments.Append("--folder") });
    }
}
