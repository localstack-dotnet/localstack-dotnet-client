namespace LocalStack.Client.Functional.Tests.Scenarios.Hosting17;

// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
public sealed class Hosting17FlociScenario : BaseHosting17Scenario, IClassFixture<FlociFixture>
{
    public Hosting17FlociScenario(FlociFixture fixture) : base((fixture ?? throw new ArgumentNullException(nameof(fixture))).GetProbeNetworkAsync)
    {
    }
}
