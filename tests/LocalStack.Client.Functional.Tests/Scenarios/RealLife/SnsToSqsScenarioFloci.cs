namespace LocalStack.Client.Functional.Tests.Scenarios.RealLife;

[Collection(nameof(FlociCollectionDefinition))]
public sealed class SnsToSqsScenarioFloci : BaseRealLife
{
    public SnsToSqsScenarioFloci(FlociFixture fixture) : base(fixture)
    {
    }
}
