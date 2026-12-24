namespace LocalStack.Client.Functional.Tests.Scenarios.EndpointPrecedence;

/// <summary>
/// Emulator B of the endpoint precedence scenarios: a token-free LocalStack that an AWS-standard endpoint setting names
/// while the Client's own configuration names the collection's emulator A.
/// </summary>
// slopwatch-ignore: SW002 xUnit creates class fixtures only for public types.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public class fixtures.")]
public sealed class SecondEmulatorFixture : IAsyncLifetime
{
    private readonly LocalStackContainer _container = TestContainers.LocalStackBuilder(TestConstants.LocalStackV414).Build();
    private Task? _connection;

    /// <summary>The name other containers on the probe network use to reach B.</summary>
    public string Host => _container.Name.TrimStart('/');

    public ValueTask InitializeAsync() => new(_container.StartAsync());

    public ValueTask DisposeAsync() => _container.DisposeAsync();

    /// <summary>Joins B to emulator A's probe network once; the scenario's cases run sequentially.</summary>
    internal Task ConnectAsync(ProbeNetwork probeNetwork) => _connection ??= probeNetwork.ConnectAsync(_container);
}
