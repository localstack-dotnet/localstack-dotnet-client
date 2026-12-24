namespace LocalStack.Client.Functional.Tests.Scenarios.EndpointPrecedence;

// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(LocalStackCollectionV414))]
public sealed class EndpointPrecedenceLegacyScenario : BaseEndpointPrecedenceScenario, IClassFixture<SecondEmulatorFixture>
{
    public EndpointPrecedenceLegacyScenario(LocalStackFixtureV414 fixture, SecondEmulatorFixture emulatorB)
        : base((fixture ?? throw new ArgumentNullException(nameof(fixture))).GetProbeNetworkAsync, emulatorB)
    {
    }
}
