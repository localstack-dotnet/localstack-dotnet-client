namespace LocalStack.Client.Functional.Tests.Scenarios.IdenticalDualConfiguration;

[Collection(nameof(FlociCollectionDefinition))]
public sealed class IdenticalDualConfigurationFlociScenario : BaseIdenticalDualConfigurationScenario
{
    public IdenticalDualConfigurationFlociScenario(FlociFixture fixture) : base((fixture ?? throw new ArgumentNullException(nameof(fixture))).GetProbeNetworkAsync)
    {
    }
}
