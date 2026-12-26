namespace LocalStack.Build.CakeTasks;

/// <summary>Builds the solution.</summary>
[TaskName("build"), IsDependentOn(typeof(InitTask))]
public sealed class BuildTask : FrostingTask<BuildContext>
{
    /// <inheritdoc />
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
