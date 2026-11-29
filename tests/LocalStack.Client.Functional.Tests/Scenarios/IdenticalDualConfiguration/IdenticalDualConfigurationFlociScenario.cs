namespace LocalStack.Client.Functional.Tests.Scenarios.IdenticalDualConfiguration;

// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(FlociCollectionDefinition))]
public sealed class IdenticalDualConfigurationFlociScenario : BaseIdenticalDualConfigurationScenario
{
    public IdenticalDualConfigurationFlociScenario(FlociFixture fixture) : base((fixture ?? throw new ArgumentNullException(nameof(fixture))).GetProbeNetworkAsync)
    {
    }
}
