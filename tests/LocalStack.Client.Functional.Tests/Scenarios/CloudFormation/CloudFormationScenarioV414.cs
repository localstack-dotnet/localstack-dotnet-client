namespace LocalStack.Client.Functional.Tests.Scenarios.CloudFormation;

// slopwatch-ignore: SW002 xUnit discovers only public test classes; remove if xUnit changes that requirement.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(LocalStackCollectionV414))]
public sealed class CloudFormationScenarioV414 : BaseCloudFormationScenario
{
    public CloudFormationScenarioV414(LocalStackFixtureV414 localStackFixtureV414) : base(localStackFixtureV414)
    {
    }
}
