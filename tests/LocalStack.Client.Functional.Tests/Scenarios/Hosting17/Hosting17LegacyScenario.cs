namespace LocalStack.Client.Functional.Tests.Scenarios.Hosting17;

// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(LocalStackCollectionV414))]
public sealed class Hosting17LegacyScenario : BaseHosting17Scenario
{
    public Hosting17LegacyScenario(LocalStackFixtureV414 fixture) : base((fixture ?? throw new ArgumentNullException(nameof(fixture))).GetProbeNetworkAsync)
    {
    }
}
