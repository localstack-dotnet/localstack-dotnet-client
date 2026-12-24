namespace LocalStack.Client.Functional.Tests.Fixtures;

// slopwatch-ignore: SW002 xUnit discovers only public collection definitions.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public collection definitions for discovery.")]
[CollectionDefinition(nameof(FixtureEnvironmentCollectionDefinition), DisableParallelization = true)]
public sealed class FixtureEnvironmentCollectionDefinition;
