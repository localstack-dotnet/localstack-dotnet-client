using System.Globalization;
using System.Threading.Tasks;

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>
/// Holds a <see cref="CultureScope" /> while <see cref="ParallelCultureControlTests" /> runs in parallel. Neither class is in the
/// SDK contract collection, which never runs in parallel because its tests change process environment variables.
/// </summary>
public sealed class CultureScopeIsolationTests
{
    [Fact]
    public async Task CultureScope_Should_Stay_Invariant_While_A_Parallel_Test_Uses_Another_Culture()
    {
        using var culture = new CultureScope();
        CultureScopeIsolationGate.ScopeEntered.Release();

        await CultureScopeIsolationGate.WaitForAsync(CultureScopeIsolationGate.ControlChecked, "check its culture", TestContext.Current.CancellationToken)
                                       .ConfigureAwait(true);

        Assert.Same(CultureInfo.InvariantCulture, CultureInfo.CurrentCulture);
        Assert.Same(CultureInfo.InvariantCulture, CultureInfo.CurrentUICulture);
    }
}
