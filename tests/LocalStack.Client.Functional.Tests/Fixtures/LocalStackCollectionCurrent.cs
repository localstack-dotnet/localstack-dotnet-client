namespace LocalStack.Client.Functional.Tests.Fixtures;

[CollectionDefinition(nameof(LocalStackCollectionCurrent))]
public class LocalStackCollectionCurrent : ICollectionFixture<LocalStackFixtureCurrent>, ICollectionFixture<TestFixture>;
