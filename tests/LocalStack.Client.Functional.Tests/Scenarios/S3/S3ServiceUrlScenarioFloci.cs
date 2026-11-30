namespace LocalStack.Client.Functional.Tests.Scenarios.S3;

// The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.
// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(FlociCollectionDefinition))]
public sealed class S3ServiceUrlScenarioFloci : BaseS3Scenario
{
    public S3ServiceUrlScenarioFloci(FlociFixture fixture) : base(fixture, useServiceUrl: true)
    {
    }
}
