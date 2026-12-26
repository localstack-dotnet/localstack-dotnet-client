namespace LocalStack.Client.Functional.Tests.Scenarios.EndpointPrecedence;

[Collection(nameof(LocalStackCollectionV414))]
public sealed class EndpointPrecedenceLegacyScenario : BaseEndpointPrecedenceScenario, IClassFixture<SecondEmulatorFixture>
{
    public EndpointPrecedenceLegacyScenario(LocalStackFixtureV414 fixture, SecondEmulatorFixture emulatorB)
        : base((fixture ?? throw new ArgumentNullException(nameof(fixture))).GetProbeNetworkAsync, emulatorB)
    {
    }
}
