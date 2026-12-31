namespace LocalStack.Client.Functional.Tests.Fixtures;

public sealed class LocalStackFixtureV414 : LocalStackFixtureBase
{
    public LocalStackFixtureV414() : base(TestContainers.LocalStackBuilder(TestConstants.LocalStackV414))
    {
    }

    protected override Task SaveLogAsync() => TestContainers.SaveLogAsync(LocalStackContainer);
}
