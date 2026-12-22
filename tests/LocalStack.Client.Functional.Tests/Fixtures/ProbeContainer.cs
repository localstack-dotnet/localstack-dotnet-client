using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;

namespace LocalStack.Client.Functional.Tests.Fixtures;

/// <summary>Launches a probe executable in a fresh .NET runtime container on a probe network and checks its result.</summary>
internal static class ProbeContainer
{
    /// <summary>
    /// Builds a container that runs <paramref name="probeName" /> with <paramref name="arguments" /> followed by <paramref name="successMessage" />,
    /// which the probe prints when it passes. The caller adds the probe's environment.
    /// </summary>
    public static ContainerBuilder Create(ProbeNetwork probeNetwork, string probeName, string successMessage, params string[] arguments)
    {
        ArgumentNullException.ThrowIfNull(probeNetwork);

        string[] command = [$"/probe/{probeName}.dll", .. arguments, successMessage];

        // Copy only the test build's assemblies and runtime metadata, not its working directory or environment.
        var builder = new ContainerBuilder($"mcr.microsoft.com/dotnet/runtime:{Environment.Version.Major.ToString(CultureInfo.InvariantCulture)}.0")
            .WithNetwork(probeNetwork.Network)
            .WithEntrypoint("dotnet")
            .WithCommand(command)
            // Wait for the probe to exit, passed or failed, so a failure is reported at once instead of after the timeout.
            .WithWaitStrategy(Wait.ForUnixContainer().AddCustomWaitStrategy(
                new UntilExited(), options => options.WithMode(WaitStrategyMode.OneShot).WithTimeout(TimeSpan.FromMinutes(3))))
            .WithCleanUp(true);

        var files = Directory.EnumerateFiles(AppContext.BaseDirectory, "*.dll")
            .Concat([
                Path.Combine(AppContext.BaseDirectory, $"{probeName}.runtimeconfig.json"),
                Path.Combine(AppContext.BaseDirectory, $"{probeName}.deps.json"),
            ]);
        foreach (var file in files)
        {
            builder = builder.WithResourceMapping(new FileInfo(file), new FileInfo($"/probe/{Path.GetFileName(file)}"));
        }

        return builder;
    }

    /// <summary>Starts the probe and fails the test with both log streams unless it exits with code 0 after printing <paramref name="successMessage" />.</summary>
    public static async Task RunAsync(ContainerBuilder builder, string successMessage, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(builder);

        var probe = builder.Build();
        await using (probe.ConfigureAwait(true))
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromMinutes(4));
            await StartWithDiagnosticsAsync(probe, timeout.Token).ConfigureAwait(true);
            var exitCode = await probe.GetExitCodeAsync(timeout.Token).ConfigureAwait(true);
            (var stdout, var stderr) = await probe.GetLogsAsync(ct: timeout.Token).ConfigureAwait(true);
            Assert.True(exitCode == 0 && stdout.Contains(successMessage, StringComparison.Ordinal), $"Probe exited {exitCode.ToString(CultureInfo.InvariantCulture)}.\n{stdout}\n{stderr}");
        }
    }

    private sealed class UntilExited : IWaitUntil
    {
        public Task<bool> UntilAsync(IContainer container) => Task.FromResult(container.State == TestcontainersStates.Exited);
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
