namespace LocalStack.Client.Functional.Tests.Scenarios.SNS;

[Collection(nameof(LocalStackCollectionCurrent))]
[Trait("LocalStackAuth", "Required")]
public sealed class SnsScenarioCurrent : BaseSnsScenario
{
    public SnsScenarioCurrent(LocalStackFixtureCurrent localStackFixtureCurrent) : base(localStackFixtureCurrent)
    {
    }
}
