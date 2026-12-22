namespace LocalStack.Client.Functional.Tests.Scenarios.RealLife;

// The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.
[Collection(nameof(LocalStackCollectionV414))]
public sealed class SnsToSqsServiceUrlScenarioV414 : BaseRealLife
{
    public SnsToSqsServiceUrlScenarioV414(LocalStackFixtureV414 localStackFixtureV414) : base(localStackFixtureV414, useServiceUrl: true)
    {
    }
}
