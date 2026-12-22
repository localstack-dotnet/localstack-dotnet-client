namespace LocalStack.Client.Functional.Tests.Scenarios.IdenticalDualConfiguration;

[Collection(nameof(LocalStackCollectionV414))]
public sealed class IdenticalDualConfigurationLegacyScenario : BaseIdenticalDualConfigurationScenario
{
    public IdenticalDualConfigurationLegacyScenario(LocalStackFixtureV414 fixture) : base((fixture ?? throw new ArgumentNullException(nameof(fixture))).GetProbeNetworkAsync)
    {
    }
}
