namespace LocalStack.Client.Functional.Tests.Scenarios.CloudFormation;

// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(FlociCollectionDefinition))]
public sealed class CloudFormationScenarioFloci : BaseCloudFormationScenario
{
    public CloudFormationScenarioFloci(FlociFixture fixture) : base(fixture)
    {
    }
}
