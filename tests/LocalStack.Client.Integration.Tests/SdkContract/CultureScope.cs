using System.Globalization;

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>Pins the current culture and UI culture to invariant for one SDK contract test, and restores both on dispose.</summary>
/// <remarks>
/// The AWS SDK derives endpoint setting names with culture-sensitive casing (https://github.com/aws/aws-sdk-net/issues/4607),
/// so the contract tests fix the culture for their own duration instead of depending on the machine. The culture flows with
/// the test's execution context, so a test running in parallel keeps its own culture; <see cref="CultureScopeIsolationTests" />
/// proves that.
/// </remarks>
internal sealed class CultureScope : IDisposable
{
    private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
    private readonly CultureInfo _uiCulture = CultureInfo.CurrentUICulture;

    public CultureScope()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
    }

    public void Dispose()
    {
        CultureInfo.CurrentCulture = _culture;
        CultureInfo.CurrentUICulture = _uiCulture;
    }
}
