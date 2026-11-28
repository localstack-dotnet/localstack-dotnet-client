namespace LocalStack.Client.Functional.Tests.Fixtures;

// slopwatch-ignore: SW002 Public xUnit scenario bases expose this fixture contract; remove if their API no longer needs it.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Public xUnit scenario bases expose this fixture contract.")]
public interface ILocalStackFixture
{
    LocalStackContainer LocalStackContainer { get; }
}
