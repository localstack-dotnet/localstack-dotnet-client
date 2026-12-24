namespace LocalStack.Client.Functional.Tests.Scenarios.DynamoDb;

// slopwatch-ignore: SW002 xUnit discovers only public test classes; remove if xUnit changes that requirement.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(LocalStackCollectionCurrent))]
[Trait("LocalStackAuth", "Required")]
public sealed class DynamoDbScenarioCurrent : BaseDynamoDbScenario
{
    public DynamoDbScenarioCurrent(LocalStackFixtureCurrent localStackFixtureCurrent) : base(localStackFixtureCurrent)
    {
    }
}
