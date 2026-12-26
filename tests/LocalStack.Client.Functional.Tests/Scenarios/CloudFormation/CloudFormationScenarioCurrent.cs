namespace LocalStack.Client.Functional.Tests.Scenarios.CloudFormation;

// slopwatch-ignore: SW002 xUnit discovers only public test classes; remove if xUnit changes that requirement.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(LocalStackCollectionCurrent))]
[Trait("LocalStackAuth", "Required")]
public sealed class CloudFormationScenarioCurrent : BaseCloudFormationScenario
{
    public CloudFormationScenarioCurrent(LocalStackFixtureCurrent localStackFixtureCurrent) : base(localStackFixtureCurrent)
    {
    }
}
