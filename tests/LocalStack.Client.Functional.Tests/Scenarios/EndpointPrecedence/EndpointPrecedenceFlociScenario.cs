namespace LocalStack.Client.Functional.Tests.Scenarios.EndpointPrecedence;

[Collection(nameof(FlociCollectionDefinition))]
public sealed class EndpointPrecedenceFlociScenario : BaseEndpointPrecedenceScenario, IClassFixture<SecondEmulatorFixture>
{
    public EndpointPrecedenceFlociScenario(FlociFixture fixture, SecondEmulatorFixture emulatorB)
        : base((fixture ?? throw new ArgumentNullException(nameof(fixture))).GetProbeNetworkAsync, emulatorB)
    {
    }
}
