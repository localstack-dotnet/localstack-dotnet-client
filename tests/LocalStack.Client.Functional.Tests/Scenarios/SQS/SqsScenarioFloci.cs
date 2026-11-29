namespace LocalStack.Client.Functional.Tests.Scenarios.SQS;

// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(FlociCollectionDefinition))]
public sealed class SqsScenarioFloci : BaseSqsScenario
{
    public SqsScenarioFloci(FlociFixture fixture) : base(fixture)
    {
    }
}
