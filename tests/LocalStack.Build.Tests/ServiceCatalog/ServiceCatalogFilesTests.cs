using System.Threading.Tasks;
using LocalStack.Build.ServiceCatalog;

namespace LocalStack.Build.Tests.ServiceCatalog;

public sealed class ServiceCatalogFilesTests
{
    private const string Ledger = "catalog/ledger.json";
    private const string Lock = "catalog/catalog.lock.json";

    [Fact]
    public async Task Generate_Should_Give_The_Committed_Files_From_The_Pinned_Ledger()
    {
        var scenario = await CreateScenarioAsync();

        var generated = new ServiceCatalogFiles(scenario.Context).Generate();

        Assert.Equal(2, generated.Count);

        foreach (var (path, content) in generated)
        {
            var committed = await BuildScenario.ReadRealAsync(path);
            Assert.Equal(committed, content);
        }
    }

    [Fact]
    public async Task Generate_Should_Refuse_A_Ledger_That_Is_Not_The_Pinned_One()
    {
        var scenario = await CreateScenarioAsync();
        scenario.With(Ledger, "{}");

        var error = Assert.Throws<CakeException>(new ServiceCatalogFiles(scenario.Context).Generate);

        Assert.Contains("SHA-256", error.Message, StringComparison.Ordinal);
    }

    private static async Task<BuildScenario> CreateScenarioAsync()
    {
        var ledger = await BuildScenario.ReadRealAsync(Ledger);
        var pin = await BuildScenario.ReadRealAsync(Lock);

        return new BuildScenario().With(Ledger, ledger).With(Lock, pin);
    }
}
