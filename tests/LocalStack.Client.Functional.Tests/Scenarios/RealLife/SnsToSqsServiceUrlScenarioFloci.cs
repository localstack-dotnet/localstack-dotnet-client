namespace LocalStack.Client.Functional.Tests.Scenarios.RealLife;

// The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.
[Collection(nameof(FlociCollectionDefinition))]
public sealed class SnsToSqsServiceUrlScenarioFloci : BaseRealLife
{
    public SnsToSqsServiceUrlScenarioFloci(FlociFixture fixture) : base(fixture, useServiceUrl: true)
    {
    }
}
