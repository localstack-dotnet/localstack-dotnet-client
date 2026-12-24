namespace LocalStack.Client.Functional.Tests.Scenarios.RealLife;

// The same scenarios with LocalStack:Config:UseServiceUrl on, so each client uses an explicit endpoint instead of the proxy.
// slopwatch-ignore: SW002 xUnit discovers only public test classes; remove if xUnit changes that requirement.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(LocalStackCollectionCurrent))]
[Trait("LocalStackAuth", "Required")]
public sealed class SnsToSqsServiceUrlScenarioCurrent : BaseRealLife
{
    public SnsToSqsServiceUrlScenarioCurrent(LocalStackFixtureCurrent localStackFixtureCurrent) : base(localStackFixtureCurrent, useServiceUrl: true)
    {
    }
}
