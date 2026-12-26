namespace LocalStack.Client.Functional.Tests.Scenarios.RealLife;

/// <summary>The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.</summary>
[Collection(nameof(FlociCollectionDefinition))]
public sealed class SnsToSqsServiceUrlScenarioFloci : BaseRealLife
{
    public SnsToSqsServiceUrlScenarioFloci(FlociFixture fixture) : base(fixture, useServiceUrl: true)
    {
    }
}
