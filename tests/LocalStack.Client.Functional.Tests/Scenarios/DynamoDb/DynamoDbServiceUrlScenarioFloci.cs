namespace LocalStack.Client.Functional.Tests.Scenarios.DynamoDb;

// The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.
[Collection(nameof(FlociCollectionDefinition))]
public sealed class DynamoDbServiceUrlScenarioFloci : BaseDynamoDbScenario
{
    public DynamoDbServiceUrlScenarioFloci(FlociFixture fixture) : base(fixture, useServiceUrl: true)
    {
    }
}
