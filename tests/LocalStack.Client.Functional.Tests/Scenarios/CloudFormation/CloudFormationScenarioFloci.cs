namespace LocalStack.Client.Functional.Tests.Scenarios.CloudFormation;

[Collection(nameof(FlociCollectionDefinition))]
public sealed class CloudFormationScenarioFloci : BaseCloudFormationScenario
{
    public CloudFormationScenarioFloci(FlociFixture fixture) : base(fixture)
    {
    }
}
