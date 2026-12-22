namespace LocalStack.Client.Functional.Tests.Scenarios.S3;

[Collection(nameof(FlociCollectionDefinition))]
public sealed class S3ScenarioFloci : BaseS3Scenario
{
    public S3ScenarioFloci(FlociFixture fixture) : base(fixture)
    {
    }
}
