namespace LocalStack.Client.Functional.Tests.Scenarios.S3;

// The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.
[Collection(nameof(FlociCollectionDefinition))]
public sealed class S3ServiceUrlScenarioFloci : BaseS3Scenario
{
    public S3ServiceUrlScenarioFloci(FlociFixture fixture) : base(fixture, useServiceUrl: true)
    {
    }
}
