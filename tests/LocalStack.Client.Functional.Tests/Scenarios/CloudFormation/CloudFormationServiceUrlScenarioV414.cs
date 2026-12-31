namespace LocalStack.Client.Functional.Tests.Scenarios.CloudFormation;

/// <summary>The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.</summary>
[Collection(nameof(LocalStackCollectionV414))]
public sealed class CloudFormationServiceUrlScenarioV414 : BaseCloudFormationScenario
{
    public CloudFormationServiceUrlScenarioV414(LocalStackFixtureV414 localStackFixtureV414) : base(localStackFixtureV414, useServiceUrl: true)
    {
    }
}
