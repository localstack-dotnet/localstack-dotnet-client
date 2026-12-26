namespace LocalStack.Client.Tests.SessionTests;

/// <summary>Tests that change process environment variables; they never run in parallel with other tests.</summary>
[CollectionDefinition(nameof(ProcessEnvironmentCollectionDefinition), DisableParallelization = true)]
public sealed class ProcessEnvironmentCollectionDefinition;
