using DotNet.Testcontainers.Containers;

namespace LocalStack.Client.Functional.Tests.Fixtures;

// slopwatch-ignore: SW002 xUnit discovers fixture classes through public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Public xUnit tests use this fixture.")]
public sealed class FlociFixture : IAsyncLifetime, IEmulatorFixture
{
    private readonly IContainer _container = new ContainerBuilder(TestConstants.FlociImage)
        .WithName($"functional-floci-{Guid.NewGuid():N}")
        .WithTmpfsMount("/app/data")
        .WithPortBinding(4566, assignRandomHostPort: true)
        // Docker accepts connections on the published port before Floci listens, so wait for its health answer.
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(request => request.ForPort(4566).ForPath("/_localstack/health")))
        .WithCleanUp(true)
        .Build();

    private ProbeNetwork? _probeNetwork;

    public Uri HostEndpoint => new UriBuilder(Uri.UriSchemeHttp, _container.Hostname, _container.GetMappedPublicPort(4566)).Uri;

    public async ValueTask InitializeAsync()
    {
        await _container.StartAsync().ConfigureAwait(false);
        EmulatorEgressGuard.Allow(HostEndpoint);
    }

    public async ValueTask DisposeAsync()
    {
        await _container.DisposeAsync().ConfigureAwait(false);

        if (_probeNetwork is not null)
        {
            await _probeNetwork.DisposeAsync().ConfigureAwait(false);
        }

        GC.SuppressFinalize(this);
    }

    internal async Task<ProbeNetwork> GetProbeNetworkAsync()
    {
        _probeNetwork ??= await ProbeNetwork.CreateAsync(_container).ConfigureAwait(false);
        return _probeNetwork;
    }
}
