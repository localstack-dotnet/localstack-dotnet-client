using System.IO;
using System.Threading.Tasks;
using Cake.Core.Configuration;
using Cake.Core.Tooling;
using Cake.Testing;
using Moq;
using Path = System.IO.Path;

namespace LocalStack.Build.Tests;

/// <summary>A repository on Cake's own disk in memory, and the build that looks at it. Nothing writes to the real disk or starts a program.</summary>
internal sealed class BuildScenario
{
    private const string Root = "/repo";

    private readonly FakeFileSystem _disk;

    public BuildScenario()
    {
        var environment = FakeEnvironment.CreateUnixEnvironment();
        environment.WorkingDirectory = $"{Root}/build/LocalStack.Build";
        _disk = new FakeFileSystem(environment);
        _disk.CreateDirectory(environment.WorkingDirectory);

        // MSBuild answers with the declared version. Any other program is the one of the test.
        _disk.CreateFile("/usr/bin/dotnet");
        var tools = new Mock<IToolLocator>();
        tools.Setup(locator => locator.Resolve(It.IsAny<string>())).Returns("/usr/bin/dotnet");
        tools.Setup(locator => locator.Resolve(It.IsAny<IEnumerable<string>>())).Returns("/usr/bin/dotnet");
        var process = new Mock<IProcess>();
        process.Setup(running => running.GetStandardOutput()).Returns(() => [DeclaredVersion]);
        process.Setup(running => running.GetExitCode()).Returns(() => ExitCode);
        var programs = new Mock<IProcessRunner>();
        programs.Setup(runner => runner.Start(It.IsAny<FilePath>(), It.IsAny<ProcessSettings>()))
                .Callback((FilePath _, ProcessSettings settings) => OnStart(settings)).Returns(process.Object);

        var context = new CakeContext(_disk, environment, new Globber(_disk, environment), new FakeLog(), new CakeArguments(Array.Empty<string>().ToLookup(argument => argument, StringComparer.Ordinal)),
                                      programs.Object, Mock.Of<IRegistry>(), tools.Object, Mock.Of<ICakeDataService>(), Mock.Of<ICakeConfiguration>(),
                                      Mock.Of<IToolInstaller>(), Mock.Of<IServiceProvider>());
        Context = new BuildContext(context);
    }

    public BuildContext Context { get; }

    /// <summary>What <c>Directory.Build.props</c> says as the version of both packages.</summary>
    public string DeclaredVersion { get; set; } = "4.0.0";

    /// <summary>What a program does when the build starts it.</summary>
    public Action<ProcessSettings> OnStart { get; set; } = _ => { };

    /// <summary>The exit code of every program.</summary>
    public int ExitCode { get; set; }

    /// <summary>Reads a file of this repository from the real disk.</summary>
    public static Task<string> ReadRealAsync(string path)
    {
        var folder = AppContext.BaseDirectory;

        while (!File.Exists(Path.Combine(folder, "LocalStack.slnx")))
        {
            folder = Path.GetDirectoryName(folder) ?? throw new InvalidOperationException("LocalStack.slnx was not found.");
        }

        return File.ReadAllTextAsync(Path.Combine(folder, path), TestContext.Current.CancellationToken);
    }

    public BuildScenario With(string path, string text)
    {
        CreateFolder(path);
        _disk.CreateFile($"{Root}/{path}").SetContent(text);

        return this;
    }

    public BuildScenario With(string path, byte[] content)
    {
        CreateFolder(path);
        // CreateFile keeps the bytes of a file that is there already.
        _disk.EnsureFileDoesNotExist($"{Root}/{path}");
        _disk.CreateFile($"{Root}/{path}", content);

        return this;
    }

    public void Delete(string path) => _disk.GetFile($"{Root}/{path}").Delete();

    /// <summary>Cake's disk in memory asks for the folder first, as a real one does.</summary>
    private void CreateFolder(string path) => _disk.CreateDirectory(new FilePath($"{Root}/{path}").GetDirectory());
}
