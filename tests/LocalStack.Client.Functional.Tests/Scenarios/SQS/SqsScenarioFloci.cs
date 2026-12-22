namespace LocalStack.Client.Functional.Tests.Scenarios.SQS;

[Collection(nameof(FlociCollectionDefinition))]
public sealed class SqsScenarioFloci : BaseSqsScenario
{
    public SqsScenarioFloci(FlociFixture fixture) : base(fixture)
    {
    }
}
