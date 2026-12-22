using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;

namespace LocalStack.Client.Functional.Tests.Fixtures;

/// <summary>The emulator can retain its normal network for activation; consumer containers join only this network.</summary>
internal sealed class ProbeNetwork : IAsyncDisposable
{
    private ProbeNetwork(INetwork network, IContainer emulator)
    {
        Network = network;
        Emulator = emulator;
    }

    public INetwork Network { get; }

    public IContainer Emulator { get; }

    public static async Task<ProbeNetwork> CreateAsync(IContainer emulator)
    {
        var network = new NetworkBuilder()
            .WithName($"dual-config-probe-{Guid.NewGuid():N}")
            .WithCreateParameterModifier(parameters => parameters.Internal = true)
            .Build();

        await network.CreateAsync().ConfigureAwait(false);
        try
        {
            await emulator.ConnectAsync(network).ConfigureAwait(false);
            return new ProbeNetwork(network, emulator);
        }
        catch
        {
            await network.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Connects another container, such as a second emulator, to this network.</summary>
    public Task ConnectAsync(IContainer other)
    {
        ArgumentNullException.ThrowIfNull(other);

        return other.ConnectAsync(Network);
    }

    public ValueTask DisposeAsync() => Network.DisposeAsync();
}
