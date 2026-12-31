namespace LocalStack.Client.Functional.Tests.Scenarios.SQS;

/// <summary>The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.</summary>
[Collection(nameof(LocalStackCollectionCurrent))]
[Trait("LocalStackAuth", "Required")]
public sealed class SqsServiceUrlScenarioCurrent : BaseSqsScenario
{
    public SqsServiceUrlScenarioCurrent(LocalStackFixtureCurrent localStackFixtureCurrent) : base(localStackFixtureCurrent, useServiceUrl: true)
    {
    }
}
