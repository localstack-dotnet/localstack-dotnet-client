namespace LocalStack.Client.Functional.Tests.Scenarios.DynamoDb;

// The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.
[Collection(nameof(LocalStackCollectionCurrent))]
[Trait("LocalStackAuth", "Required")]
public sealed class DynamoDbServiceUrlScenarioCurrent : BaseDynamoDbScenario
{
    public DynamoDbServiceUrlScenarioCurrent(LocalStackFixtureCurrent localStackFixtureCurrent) : base(localStackFixtureCurrent, useServiceUrl: true)
    {
    }
}
