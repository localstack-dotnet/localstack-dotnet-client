using DotNet.Testcontainers.Containers;

namespace LocalStack.Client.Functional.Tests.Fixtures;

// slopwatch-ignore: SW002 xUnit discovers fixture classes through public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Public xUnit tests use this fixture.")]
public sealed class FlociFixture : IAsyncLifetime
{
    private readonly IContainer _container = new ContainerBuilder("floci/floci@sha256:eb3d63d51b9d906f956787329532c6d73c5eca30fa8ccc90c2370814a668fef2")
        .WithName($"hosting17-floci-{Guid.NewGuid():N}")
        .WithTmpfsMount("/app/data")
        .WithPortBinding(4566, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilExternalTcpPortIsAvailable(4566))
        .WithCleanUp(true)
        .Build();

    private ProbeNetwork? _probeNetwork;

    public Task InitializeAsync() => _container.StartAsync();

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync().ConfigureAwait(false);
        if (_probeNetwork is not null)
        {
            await _probeNetwork.DisposeAsync().ConfigureAwait(false);
        }
    }

    internal async Task<ProbeNetwork> GetProbeNetworkAsync()
    {
        _probeNetwork ??= await ProbeNetwork.CreateAsync(_container).ConfigureAwait(false);
        return _probeNetwork;
    }
}
