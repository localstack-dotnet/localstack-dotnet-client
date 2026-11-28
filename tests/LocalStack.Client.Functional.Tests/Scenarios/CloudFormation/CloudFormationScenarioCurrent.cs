namespace LocalStack.Client.Functional.Tests.Scenarios.CloudFormation;

[Collection(nameof(LocalStackCollectionCurrent))]
[Trait("LocalStackAuth", "Required")]
public sealed class CloudFormationScenarioCurrent : BaseCloudFormationScenario
{
    public CloudFormationScenarioCurrent(TestFixture testFixture, LocalStackFixtureCurrent localStackFixtureCurrent) : base(testFixture, localStackFixtureCurrent)
    {
    }
}
