namespace LocalStack.Build;

[TaskName("Default"), IsDependentOn(typeof(TestTask))]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class DefaultTask : FrostingTask;
#pragma warning restore CA1515
