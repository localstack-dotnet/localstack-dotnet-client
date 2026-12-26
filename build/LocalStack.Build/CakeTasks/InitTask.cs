namespace LocalStack.Build;

[TaskName("init")]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class InitTask : FrostingTask<BuildContext>
#pragma warning restore CA1515
{
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ConsoleHelper.WriteRule("Initialization");
        ConsoleHelper.WriteHeader();

        context.StartProcess("dotnet", new ProcessSettings { Arguments = "--info" });
    }
}
