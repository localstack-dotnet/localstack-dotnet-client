namespace LocalStack.Client.Functional.Tests.Scenarios.RealLife;

/// <summary>The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.</summary>
[Collection(nameof(LocalStackCollectionCurrent))]
[Trait("LocalStackAuth", "Required")]
public sealed class SnsToSqsServiceUrlScenarioCurrent : BaseRealLife
{
    public SnsToSqsServiceUrlScenarioCurrent(LocalStackFixtureCurrent localStackFixtureCurrent) : base(localStackFixtureCurrent, useServiceUrl: true)
    {
    }
}
