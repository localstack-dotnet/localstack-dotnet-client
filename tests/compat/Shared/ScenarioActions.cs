namespace LocalStack.Client.Compat.Harness;

/// <summary>What the scenario does with the client after creating it.</summary>
internal static class ScenarioActions
{
    public const string None = "none";
    public const string SetClientRegion = "setClientRegion";

    /// <summary>User code assigns <c>Config.RegionEndpoint</c> directly after creation (known limit KL-1).</summary>
    public const string AssignRegionEndpoint = "assignRegionEndpoint";
    public const string Presign = "presign";
    public const string PutBucket = "putBucket";
    public const string DeleteBucket = "deleteBucket";
    public const string PutObject = "putObject";

    /// <summary>The region <see cref="SetClientRegion" /> moves the client to.</summary>
    public const string NewRegion = "eu-west-1";
}
