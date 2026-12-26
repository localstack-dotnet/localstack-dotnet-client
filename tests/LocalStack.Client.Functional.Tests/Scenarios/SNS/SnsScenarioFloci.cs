namespace LocalStack.Client.Functional.Tests.Scenarios.SNS;

[Collection(nameof(FlociCollectionDefinition))]
public sealed class SnsScenarioFloci : BaseSnsScenario
{
    public SnsScenarioFloci(FlociFixture fixture) : base(fixture)
    {
    }
}
