namespace LocalStack.Client.Functional.Tests.Scenarios.EndpointPrecedence;

[Collection(nameof(LocalStackCollectionCurrent))]
[Trait("LocalStackAuth", "Required")]
public sealed class EndpointPrecedenceCurrentScenario : BaseEndpointPrecedenceScenario, IClassFixture<SecondEmulatorFixture>
{
    public EndpointPrecedenceCurrentScenario(LocalStackFixtureCurrent fixture, SecondEmulatorFixture emulatorB)
        : base((fixture ?? throw new ArgumentNullException(nameof(fixture))).GetProbeNetworkAsync, emulatorB)
    {
    }
}
