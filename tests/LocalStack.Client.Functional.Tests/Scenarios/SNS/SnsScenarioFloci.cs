namespace LocalStack.Client.Functional.Tests.Scenarios.SNS;

// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(FlociCollectionDefinition))]
public sealed class SnsScenarioFloci : BaseSnsScenario
{
    public SnsScenarioFloci(FlociFixture fixture) : base(fixture)
    {
    }
}
