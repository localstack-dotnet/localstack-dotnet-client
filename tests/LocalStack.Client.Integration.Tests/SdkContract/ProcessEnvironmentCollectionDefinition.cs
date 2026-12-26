[assembly: AssemblyFixture(typeof(ProcessEnvironmentScope))]

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>Runs tests that change process environment variables alone, never in parallel with any other test.</summary>
// slopwatch-ignore: SW002 xUnit discovers only public collection definitions.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public collection definitions for discovery.")]
[CollectionDefinition(nameof(ProcessEnvironmentCollectionDefinition), DisableParallelization = true)]
public sealed class ProcessEnvironmentCollectionDefinition;
