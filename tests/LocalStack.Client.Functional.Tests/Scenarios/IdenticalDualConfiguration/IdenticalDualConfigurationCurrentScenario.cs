namespace LocalStack.Client.Functional.Tests.Scenarios.IdenticalDualConfiguration;

[Collection(nameof(LocalStackCollectionCurrent))]
[Trait("LocalStackAuth", "Required")]
public sealed class IdenticalDualConfigurationCurrentScenario : BaseIdenticalDualConfigurationScenario
{
    public IdenticalDualConfigurationCurrentScenario(LocalStackFixtureCurrent fixture) : base((fixture ?? throw new ArgumentNullException(nameof(fixture))).GetProbeNetworkAsync)
    {
    }
}
