namespace LocalStack.Client.Functional.Tests.Fixtures;

// slopwatch-ignore: SW002 xUnit discovers only public collection definitions; remove if xUnit changes that requirement.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public collection definitions for discovery.")]
[CollectionDefinition(nameof(LocalStackCollectionCurrent))]
public class LocalStackCollectionCurrent : ICollectionFixture<LocalStackFixtureCurrent>;
