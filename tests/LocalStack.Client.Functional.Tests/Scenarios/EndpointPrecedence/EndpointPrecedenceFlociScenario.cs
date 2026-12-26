namespace LocalStack.Client.Functional.Tests.Scenarios.EndpointPrecedence;

// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(FlociCollectionDefinition))]
public sealed class EndpointPrecedenceFlociScenario : BaseEndpointPrecedenceScenario, IClassFixture<SecondEmulatorFixture>
{
    public EndpointPrecedenceFlociScenario(FlociFixture fixture, SecondEmulatorFixture emulatorB)
        : base((fixture ?? throw new ArgumentNullException(nameof(fixture))).GetProbeNetworkAsync, emulatorB)
    {
    }
}
