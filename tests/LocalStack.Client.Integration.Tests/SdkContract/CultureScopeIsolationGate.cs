using System.Threading;
using System.Threading.Tasks;

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>Lines up <see cref="CultureScopeIsolationTests" /> and <see cref="ParallelCultureControlTests" /> so they overlap.</summary>
internal static class CultureScopeIsolationGate
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    public static SemaphoreSlim ScopeEntered { get; } = new(0, 1);

    public static SemaphoreSlim ControlChecked { get; } = new(0, 1);

    /// <summary>Waits for the partner test; fails if xUnit did not run the two tests at the same time.</summary>
    public static async Task WaitForAsync(SemaphoreSlim partner, string what, CancellationToken cancellationToken)
    {
        bool entered = await partner.WaitAsync(Timeout, cancellationToken).ConfigureAwait(true);

        if (!entered)
        {
            Assert.Fail($"The partner test did not {what} within {Timeout.TotalSeconds:0} s, so the two tests did not run in parallel.");
        }
    }
}
