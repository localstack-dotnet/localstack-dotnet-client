namespace LocalStack.Build;

[TaskName("build"), IsDependentOn(typeof(InitTask))]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class BuildTask : FrostingTask<BuildContext>
#pragma warning restore CA1515
{
    public override void Run(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        ConsoleHelper.WriteInfo($"AWS SDK setup track: {context.AwsSetupTrack}");

        context.DotNetBuild(context.SlnFilePath, new DotNetBuildSettings
        {
            Configuration = context.BuildConfiguration,
            MSBuildSettings = new DotNetMSBuildSettings().WithProperty("AwsSetupTrack", context.AwsSetupTrack),
        });
    }
}
