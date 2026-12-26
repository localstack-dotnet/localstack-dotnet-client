using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using LocalStack.Build.CakeTasks.Nuget.Services;

namespace LocalStack.Build.Tests.Nuget;

/// <summary>A wrong package on NuGet.org cannot be taken back, so each refusal before the push has its test.</summary>
public sealed class ReleasePackagesTests : IAsyncLifetime
{
    private const string Client = "LocalStack.Client";
    private const string Extensions = "LocalStack.Client.Extensions";
    private const string Version = "4.0.0";
    private const string Commit = "0123456789abcdef0123456789abcdef01234567";
    private const string Dependencies = $"<group><dependency id=\"{Client}\" version=\"{Version}\" /></group>";

    private readonly BuildScenario _scenario = new();

    public async ValueTask InitializeAsync()
    {
        await AddAsync(Client, string.Empty);
        await AddAsync(Extensions, Dependencies);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Check_Should_Accept_Both_Packages_Of_One_Release() => await CheckAsync();

    [Fact]
    public async Task Check_Should_Accept_A_Suffix_Behind_The_Declared_Version()
    {
        const string candidate = "4.0.0-rc.1";
        _scenario.Delete(File(Client));
        _scenario.Delete(File(Extensions));
        await AddAsync(Client, string.Empty, candidate);
        await AddAsync(Extensions, Dependencies.Replace(Version, candidate, StringComparison.Ordinal), candidate);

        await CheckAsync(candidate);
    }

    [Fact]
    public async Task Check_Should_Refuse_A_Version_That_Is_Not_The_Declared_One()
    {
        _scenario.DeclaredVersion = "4.0.1";

        await RefusesAsync("Directory.Build.props says 4.0.1");
    }

    [Fact]
    public async Task Check_Should_Refuse_One_Package_Alone()
    {
        _scenario.Delete(File(Extensions));

        await RefusesAsync("needs exactly");
    }

    [Fact]
    public async Task Check_Should_Refuse_A_Package_Of_An_Earlier_Run()
    {
        await AddAsync(Client, string.Empty, "3.9.9");

        await RefusesAsync("LocalStack.Client.3.9.9.nupkg");
    }

    [Theory]
    [InlineData(Client, "4.0.1", Commit, "holds the package 'LocalStack.Client 4.0.1'")]
    [InlineData("LocalStack.Klient", Version, Commit, "holds the package 'LocalStack.Klient 4.0.0'")]
    [InlineData(Client, Version, "0123456", "packed from the commit '0123456'")]
    public async Task Check_Should_Refuse_What_The_Package_Says_About_Itself(string id, string version, string commit, string message)
    {
        var package = await PackAsync(Client, id, version, commit, string.Empty);
        _scenario.With(File(Client), package);

        await RefusesAsync(message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("<group />")]
    [InlineData($"<group><dependency id=\"{Client}\" version=\"4.0.9\" /></group>")]
    [InlineData($"{Dependencies}<group><dependency id=\"AWSSDK.Core\" version=\"4.0.0\" /></group>")]
    public async Task Check_Should_Refuse_Extensions_That_Need_Another_Client_Or_None(string dependencies)
    {
        await AddAsync(Extensions, dependencies);

        await RefusesAsync("must need LocalStack.Client 4.0.0 on every framework");
    }

    private static string File(string id, string version = Version) => $"artifacts/{id}.{version}.nupkg";

    private static async Task<byte[]> PackAsync(string fileId, string id, string version, string commit, string dependencies)
    {
        var manifest = $"""
            <package xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd"><metadata>
              <id>{id}</id><version>{version}</version><repository type="git" commit="{commit}" /><dependencies>{dependencies}</dependencies>
            </metadata></package>
            """;
        await using var package = new MemoryStream();

        await using (var archive = await ZipArchive.CreateAsync(package, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, TestContext.Current.CancellationToken))
        await using (var entry = await archive.CreateEntry($"{fileId}.nuspec").OpenAsync(TestContext.Current.CancellationToken))
        {
            await entry.WriteAsync(Encoding.UTF8.GetBytes(manifest), TestContext.Current.CancellationToken);
        }

        return package.ToArray();
    }

    private async Task AddAsync(string id, string dependencies, string version = Version)
    {
        var package = await PackAsync(id, id, version, Commit, dependencies);
        _scenario.With(File(id, version), package);
    }

    private Task CheckAsync(string version = Version) => new ReleasePackages(_scenario.Context).CheckAsync(version, Commit);

    private async Task RefusesAsync(string message)
    {
        var error = await Assert.ThrowsAsync<CakeException>(() => CheckAsync());

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
    }
}
