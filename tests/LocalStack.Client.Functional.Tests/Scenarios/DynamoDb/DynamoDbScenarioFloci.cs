namespace LocalStack.Client.Functional.Tests.Scenarios.DynamoDb;

[Collection(nameof(FlociCollectionDefinition))]
public sealed class DynamoDbScenarioFloci : BaseDynamoDbScenario
{
    public DynamoDbScenarioFloci(FlociFixture fixture) : base(fixture)
    {
    }
}
