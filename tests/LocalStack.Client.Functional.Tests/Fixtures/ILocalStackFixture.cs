namespace LocalStack.Client.Functional.Tests.Fixtures;

public interface ILocalStackFixture
{
    LocalStackContainer LocalStackContainer { get; }
}
