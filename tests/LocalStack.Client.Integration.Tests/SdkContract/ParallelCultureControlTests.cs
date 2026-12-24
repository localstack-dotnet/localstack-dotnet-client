using System.Globalization;
using System.Threading.Tasks;

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>Control for <see cref="CultureScopeIsolationTests" />: a parallel test that keeps tr-TR while the scope is held.</summary>
public sealed class ParallelCultureControlTests
{
    [Fact]
    public async Task Parallel_Test_Should_Keep_Its_Own_Culture_While_A_CultureScope_Is_Held()
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        CultureInfo uiCulture = CultureInfo.CurrentUICulture;
        var turkish = new CultureInfo("tr-TR");
        try
        {
            CultureInfo.CurrentCulture = turkish;
            CultureInfo.CurrentUICulture = turkish;

            await CultureScopeIsolationGate.WaitForAsync(CultureScopeIsolationGate.ScopeEntered, "enter its scope", TestContext.Current.CancellationToken)
                                           .ConfigureAwait(true);

            Assert.Equal("tr-TR", CultureInfo.CurrentCulture.Name);
            Assert.Equal("tr-TR", CultureInfo.CurrentUICulture.Name);
        }
        finally
        {
            // Release the holder whatever happened, so it never waits for its timeout.
            CultureScopeIsolationGate.ControlChecked.Release();
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }
}
