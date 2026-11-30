namespace LocalStack.Client.Tests.SessionTests;

/// <summary>Tests that change process environment variables; they never run in parallel with other tests.</summary>
// slopwatch-ignore: SW002 xUnit discovers only public collection definitions.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public collection definitions for discovery.")]
[CollectionDefinition(nameof(ProcessEnvironmentCollectionDefinition), DisableParallelization = true)]
public sealed class ProcessEnvironmentCollectionDefinition;
