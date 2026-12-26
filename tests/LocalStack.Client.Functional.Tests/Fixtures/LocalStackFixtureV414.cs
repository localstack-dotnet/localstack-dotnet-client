namespace LocalStack.Client.Functional.Tests.Fixtures;

// slopwatch-ignore: SW002 Public xUnit tests and collection definitions use this fixture; remove if their fixture API changes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Public xUnit tests and collection definitions use this fixture.")]
public sealed class LocalStackFixtureV414 : LocalStackFixtureBase
{
    public LocalStackFixtureV414() : base(TestContainers.LocalStackBuilder(TestConstants.LocalStackV414))
    {
    }
}
