namespace LocalStack.Client.Functional.Tests.Scenarios.SNS;

// The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.
[Collection(nameof(FlociCollectionDefinition))]
public sealed class SnsServiceUrlScenarioFloci : BaseSnsScenario
{
    public SnsServiceUrlScenarioFloci(FlociFixture fixture) : base(fixture, useServiceUrl: true)
    {
    }
}
