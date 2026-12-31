[assembly: AssemblyFixture(typeof(TestProcessEnvironment))]

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>Runs tests that change process environment variables alone, never in parallel with any other test.</summary>
[CollectionDefinition(nameof(ProcessEnvironmentCollectionDefinition), DisableParallelization = true)]
public sealed class ProcessEnvironmentCollectionDefinition;
