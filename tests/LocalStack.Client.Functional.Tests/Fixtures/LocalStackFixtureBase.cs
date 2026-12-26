namespace LocalStack.Client.Functional.Tests.Fixtures;

// slopwatch-ignore: SW002 Public xUnit fixture classes derive from this base; remove if their public base changes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Public xUnit fixture classes derive from this base.")]
public abstract class LocalStackFixtureBase : IAsyncLifetime, IEmulatorFixture
{
    private ProbeNetwork? _probeNetwork;

    protected LocalStackFixtureBase(LocalStackBuilder localStackBuilder)
    {
        ArgumentNullException.ThrowIfNull(localStackBuilder);

        LocalStackContainer = localStackBuilder.Build();
    }

    public LocalStackContainer LocalStackContainer { get; }

    public Uri HostEndpoint => new UriBuilder(Uri.UriSchemeHttp, LocalStackContainer.Hostname, LocalStackContainer.GetMappedPublicPort(4566)).Uri;

    public async ValueTask InitializeAsync()
    {
        await LocalStackContainer.StartAsync().ConfigureAwait(false);
        EmulatorEgressGuard.Allow(HostEndpoint);
    }

    public async ValueTask DisposeAsync()
    {
        await LocalStackContainer.DisposeAsync().ConfigureAwait(false);

        if (_probeNetwork is not null)
        {
            await _probeNetwork.DisposeAsync().ConfigureAwait(false);
        }

        GC.SuppressFinalize(this);
    }

    internal async Task<ProbeNetwork> GetProbeNetworkAsync()
    {
        _probeNetwork ??= await ProbeNetwork.CreateAsync(LocalStackContainer).ConfigureAwait(false);
        return _probeNetwork;
    }
}
