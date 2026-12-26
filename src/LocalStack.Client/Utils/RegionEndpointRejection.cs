using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace LocalStack.Client.Utils;

/// <summary>
/// Answers whether clients of a configuration type reject <see cref="ClientConfig.RegionEndpoint" />, which the SDK's
/// data-plane configurations (such as <c>AmazonIotDataConfig</c>) signal only by throwing from <see cref="ClientConfig.Validate" />.
/// </summary>
/// <remarks>
/// <see cref="ClientConfig.Validate" /> is not read-only: <c>AmazonS3Config.Validate()</c>, for example, switches on
/// <c>UseAccelerateEndpoint</c> for an accelerate service URL, which then makes the client constructor's own validation throw
/// for a configuration that forces path style. So the question is asked of a fresh instance of the same type that has only
/// <see cref="ClientConfig.RegionEndpoint" /> set, never of the live configuration, and the answer is kept per configuration type and region system name.
/// A direct factory call propagates a user constructor exception outside the supported creation failures unchanged.
/// </remarks>
internal static class RegionEndpointRejection
{
    private static readonly ConditionalWeakTable<Type, ConcurrentDictionary<string, bool>> Answers = new();

    /// <summary>Says whether clients with this type of configuration reject the region.</summary>
    /// <param name="liveConfig">The configuration being built; it is not changed.</param>
    /// <param name="createFresh">Creates a new configuration of the same type, or returns null when none can be created.</param>
    /// <param name="region">The region to set on the fresh instance.</param>
    internal static bool Rejects(ClientConfig liveConfig, Func<ClientConfig?> createFresh, RegionEndpoint region)
    {
        Type type = liveConfig.GetType();
        ConcurrentDictionary<string, bool> regionAnswers = Answers.GetValue(type, static _ => new(StringComparer.Ordinal));

        if (regionAnswers.TryGetValue(region.SystemName, out bool known))
        {
            return known;
        }

        ClientConfig? probe = TryCreateFresh(liveConfig, createFresh);

        if (probe is null)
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

        regionAnswers.TryAdd(region.SystemName, rejects);
        return rejects;
    }

    private static ClientConfig? TryCreateFresh(ClientConfig liveConfig, Func<ClientConfig?> createFresh)
    {
        ClientConfig? probe;
        try
        {
            probe = createFresh();
        }
        catch (Exception exception) when (exception is MemberAccessException or TargetInvocationException or NotSupportedException or InvalidOperationException)
        {
            // MemberAccessException also covers a missing or inaccessible constructor.
            return null;
        }

        return probe is not null && probe.GetType() == liveConfig.GetType() && !ReferenceEquals(probe, liveConfig)
            ? probe
            : null;
    }
}
