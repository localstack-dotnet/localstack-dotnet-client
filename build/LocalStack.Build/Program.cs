
return new CakeHost().UseContext<BuildContext>().Run(args);

[TaskName("Default"), IsDependentOn(typeof(TestTask))]
public class DefaultTask : FrostingTask;