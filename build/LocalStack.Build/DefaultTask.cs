using LocalStack.Build.CakeTasks;

namespace LocalStack.Build;

[TaskName("Default"), IsDependentOn(typeof(TestTask))]
public sealed class DefaultTask : FrostingTask;
