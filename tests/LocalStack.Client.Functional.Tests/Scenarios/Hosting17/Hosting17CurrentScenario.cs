namespace LocalStack.Client.Functional.Tests.Scenarios.Hosting17;

// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(LocalStackCollectionCurrent))]
[Trait("LocalStackAuth", "Required")]
public sealed class Hosting17CurrentScenario : BaseHosting17Scenario
{
    public Hosting17CurrentScenario(LocalStackFixtureCurrent fixture) : base((fixture ?? throw new ArgumentNullException(nameof(fixture))).GetProbeNetworkAsync)
    {
    }
}
