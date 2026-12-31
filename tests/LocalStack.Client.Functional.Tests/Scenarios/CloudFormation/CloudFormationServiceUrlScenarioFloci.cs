namespace LocalStack.Client.Functional.Tests.Scenarios.CloudFormation;

/// <summary>The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.</summary>
[Collection(nameof(FlociCollectionDefinition))]
public sealed class CloudFormationServiceUrlScenarioFloci : BaseCloudFormationScenario
{
    public CloudFormationServiceUrlScenarioFloci(FlociFixture fixture) : base(fixture, useServiceUrl: true)
    {
    }
}
