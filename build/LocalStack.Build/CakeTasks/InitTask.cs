namespace LocalStack.Build.CakeTasks;

[TaskName("init")]
public sealed class InitTask : FrostingTask<BuildContext>
{
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ConsoleHelper.WriteRule("Initialization");
        ConsoleHelper.WriteHeader();

        context.StartProcess("dotnet", new ProcessSettings { Arguments = "--info" });
    }
}
