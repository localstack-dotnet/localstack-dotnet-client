namespace LocalStack.Client.Functional.Tests.Scenarios.S3;

// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(FlociCollectionDefinition))]
public sealed class S3ScenarioFloci : BaseS3Scenario
{
    public S3ScenarioFloci(FlociFixture fixture) : base(fixture)
    {
    }
}
