namespace LocalStack.Client.Functional.Tests.Fixtures;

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
        try
        {
            await SaveLogAsync().ConfigureAwait(false);
        }
        finally
        {
            await LocalStackContainer.DisposeAsync().ConfigureAwait(false);

            if (_probeNetwork is not null)
            {
                await _probeNetwork.DisposeAsync().ConfigureAwait(false);
            }
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>Keeps the log of the container. Nothing here, because an emulator that got the auth token may have written it down.</summary>
    protected virtual Task SaveLogAsync() => Task.CompletedTask;

    internal async Task<ProbeNetwork> GetProbeNetworkAsync()
    {
        _probeNetwork ??= await ProbeNetwork.CreateAsync(LocalStackContainer).ConfigureAwait(false);
        return _probeNetwork;
    }
}
