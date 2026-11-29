using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;

namespace LocalStack.Client.Functional.Tests.Scenarios.IdenticalDualConfiguration;

/// <summary>Verifies the identical Client and AWS SDK configuration contract used by Aspire Hosting 17.0.</summary>
// slopwatch-ignore: SW002 Public xUnit scenarios inherit this shared test.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Public xUnit scenarios inherit this test.")]
public abstract class BaseIdenticalDualConfigurationScenario
{
    private readonly Func<Task<ProbeNetwork>> _getNetwork;

    private protected BaseIdenticalDualConfigurationScenario(Func<Task<ProbeNetwork>> getNetwork)
    {
        _getNetwork = getNetwork;
    }

    [Theory]
    [InlineData("di", false)]
    [InlineData("di", true)]
    [InlineData("standalone", false)]
    [InlineData("standalone", true)]
    public async Task Identical_Environment_Configuration_Should_Reach_The_Selected_Emulator(string mode, bool serviceEndpoint)
    {
        ProbeNetwork probeNetwork = await _getNetwork().ConfigureAwait(true);
        string host = probeNetwork.Emulator.Name.TrimStart('/');
        string endpoint = $"http://{host}:4566";
        string suffix = Guid.NewGuid().ToString("N");

        // Copy only the test build's assemblies and runtime metadata, not its working directory or environment.
        var builder = new ContainerBuilder($"mcr.microsoft.com/dotnet/runtime:{Environment.Version.Major}.0")
            .WithNetwork(probeNetwork.Network)
            .WithEntrypoint("dotnet")
            .WithCommand("/probe/LocalStack.Client.DualConfigurationProbe.dll",
                mode, $"dual-config-{suffix}", $"dual-config-{suffix}", serviceEndpoint.ToString(CultureInfo.InvariantCulture),
                "Dual configuration probe passed")
            .WithEnvironment("HOME", "/tmp")
            .WithEnvironment("AWS_EC2_METADATA_DISABLED", "true")
            .WithEnvironment("AWS_ACCESS_KEY_ID", "test")
            .WithEnvironment("AWS_SECRET_ACCESS_KEY", "test")
            .WithEnvironment("AWS_SESSION_TOKEN", "test")
            .WithEnvironment("AWS_REGION", "eu-central-1")
            .WithEnvironment("AWS_ENDPOINT_URL", endpoint)
            .WithEnvironment("LocalStack__UseLocalStack", "true")
            .WithEnvironment("LocalStack__Config__LocalStackHost", host)
            .WithEnvironment("LocalStack__Config__EdgePort", "4566")
            .WithEnvironment("LocalStack__Config__UseSsl", "false")
            .WithEnvironment("LocalStack__Config__UseLegacyPorts", "false")
            .WithEnvironment("LocalStack__Session__AwsAccessKeyId", "test")
            .WithEnvironment("LocalStack__Session__AwsAccessKey", "test")
            .WithEnvironment("LocalStack__Session__AwsSessionToken", "test")
            .WithEnvironment("LocalStack__Session__RegionName", "eu-central-1")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged(
                "Dual configuration probe passed", options => options.WithMode(WaitStrategyMode.OneShot).WithTimeout(TimeSpan.FromMinutes(3))))
            .WithCleanUp(true);

        if (serviceEndpoint)
        {
            builder = builder.WithEnvironment("AWS_ENDPOINT_URL_S3", endpoint);
        }

        IEnumerable<string> files = Directory.EnumerateFiles(AppContext.BaseDirectory, "*.dll")
            .Concat([
                Path.Combine(AppContext.BaseDirectory, "LocalStack.Client.DualConfigurationProbe.runtimeconfig.json"),
                Path.Combine(AppContext.BaseDirectory, "LocalStack.Client.DualConfigurationProbe.deps.json"),
            ]);
        foreach (string file in files)
        {
            builder = builder.WithResourceMapping(new FileInfo(file), new FileInfo($"/probe/{Path.GetFileName(file)}"));
        }

        IContainer probe = builder.Build();
        await using (probe.ConfigureAwait(true))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(4));
            await StartWithDiagnosticsAsync(probe, timeout.Token).ConfigureAwait(true);
            long exitCode = await probe.GetExitCodeAsync(timeout.Token).ConfigureAwait(true);
            (string stdout, string stderr) = await probe.GetLogsAsync(ct: timeout.Token).ConfigureAwait(true);
            Assert.True(exitCode == 0, $"Probe exited {exitCode}.\n{stdout}\n{stderr}");
        }
    }

    private static async Task StartWithDiagnosticsAsync(IContainer probe, CancellationToken cancellationToken)
    {
        try
        {
            await probe.StartAsync(cancellationToken).ConfigureAwait(true);
        }
        catch (Exception startupFailure)
        {
            // The startup deadline may have expired. Read both streams before the caller disposes the container.
            using var logDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            (string stdout, string stderr) logs;
            try
            {
                logs = await probe.GetLogsAsync(ct: logDeadline.Token).ConfigureAwait(true);
            }
            catch (Exception logFailure)
            {
                throw new AggregateException("Probe startup failed and its logs could not be read.", startupFailure, logFailure);
            }

            throw new System.InvalidOperationException($"Probe startup failed.\nstdout:\n{logs.stdout}\nstderr:\n{logs.stderr}", startupFailure);
        }
    }
}
