namespace LocalStack.Build.CakeTasks;

/// <summary>Shows which .NET SDK builds.</summary>
[TaskName("init")]
public sealed class InitTask : FrostingTask<BuildContext>
{
    /// <inheritdoc />
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ConsoleHelper.WriteRule("Initialization");
        ConsoleHelper.WriteHeader();

        context.StartProcess("dotnet", new ProcessSettings { Arguments = "--info" });
    }
}
