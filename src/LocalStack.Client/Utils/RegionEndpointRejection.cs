using System.Collections.Concurrent;

namespace LocalStack.Client.Utils;

/// <summary>
/// Answers whether clients of a configuration type reject <see cref="ClientConfig.RegionEndpoint" />, which the SDK's
/// data-plane configurations (such as <c>AmazonIotDataConfig</c>) signal only by throwing from <see cref="ClientConfig.Validate" />.
/// </summary>
/// <remarks>
/// <see cref="ClientConfig.Validate" /> is not read-only: <c>AmazonS3Config.Validate()</c>, for example, switches on
/// <c>UseAccelerateEndpoint</c> for an accelerate service URL, which then makes the client constructor's own validation throw
/// for a configuration that forces path style. So the question is asked of a fresh instance of the same type that has only
/// <see cref="ClientConfig.RegionEndpoint" /> set, never of the live configuration, and the answer is kept per type.
/// </remarks>
internal static class RegionEndpointRejection
{
    private static readonly ConcurrentDictionary<Type, bool> Answers = new();

    /// <param name="liveConfig">The configuration being built; it is not changed.</param>
    /// <param name="createFresh">Creates a new configuration of the same type, or returns null when none can be created.</param>
    /// <param name="region">The region to set on the fresh instance.</param>
    internal static bool Rejects(ClientConfig liveConfig, Func<ClientConfig?> createFresh, RegionEndpoint region)
    {
        Type type = liveConfig.GetType();
        if (Answers.TryGetValue(type, out bool known))
        {
            return known;
        }

        ClientConfig? probe = createFresh();
        if (probe is null || probe.GetType() != type || ReferenceEquals(probe, liveConfig))
        {
            // No separate instance of the same type to ask; the client constructor's own validation still applies.
            return false;
        }

        probe.RegionEndpoint = region;
        bool rejects;
        try
        {
            probe.Validate();
            rejects = false;
        }
        catch (AmazonClientException)
        {
            rejects = true;
        }

        Answers.TryAdd(type, rejects);
        return rejects;
    }
}
