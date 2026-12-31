using LocalStack.Build.CakeTasks;

namespace LocalStack.Build;

/// <summary>Runs the tests when no target is named.</summary>
[TaskName("Default"), IsDependentOn(typeof(TestTask))]
public sealed class DefaultTask : FrostingTask;
