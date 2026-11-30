using System.Globalization;
using System.Net;

namespace LocalStack.Build;

/// <summary>
/// Runs the functional tests under <c>strace</c> and fails when their process tree connects to any IP address outside loopback.
/// </summary>
/// <remarks>
/// The tests reach the emulators only through ports that Docker publishes on loopback, and reach Docker through its Unix socket.
/// Any other IP <c>connect()</c> is unexpected. The check sees only the traced process tree: the Docker daemon (image pulls) and
/// the containers it runs, including the emulators and probes, are outside it.
/// </remarks>
internal static partial class FunctionalEgressCheck
{
    private const int MaxReportedConnections = 20;
    private const string StraceGuidance = "Install strace (for example, 'sudo apt-get install -y strace') and run on a Linux host that allows strace to trace child processes.";

    /// <summary>
    /// Fails before the run when the check cannot work: not Linux, no strace, or a run that would restore or build.
    /// </summary>
    public static FilePath ResolveStrace(BuildContext context)
    {
        if (!context.IsRunningOnLinux())
        {
            throw new InvalidOperationException("--functional-egress-check needs Linux, because it traces the test process with strace.");
        }

        if (context.ForceBuild || context.ForceRestore)
        {
            throw new InvalidOperationException("--functional-egress-check cannot be combined with --force-build or --force-restore: a restore inside the traced run contacts NuGet. Build first, then run the tests.");
        }

        return context.Tools.Resolve("strace") ??
               throw new InvalidOperationException($"--functional-egress-check needs strace on PATH. {StraceGuidance}");
    }

    /// <summary>
    /// Makes <paramref name="settings"/> start <c>dotnet test</c> through strace, which writes all <c>connect()</c> and <c>exit_group()</c> calls of the process tree to <paramref name="traceFile"/>.
    /// </summary>
    public static void Apply(DotNetTestSettings settings, FilePath strace, FilePath traceFile)
    {
        string dotnetHost = System.Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ??
                            throw new InvalidOperationException("DOTNET_HOST_PATH is not set; run the build through the dotnet CLI.");

        Func<ProcessArgumentBuilder, ProcessArgumentBuilder>? testArguments = settings.ArgumentCustomization;
        settings.ToolPath = strace;
        settings.ArgumentCustomization = args =>
        {
            ProcessArgumentBuilder dotnetArguments = testArguments is null ? args : testArguments(args);
            var traced = new ProcessArgumentBuilder();

            // A process exit shows tracing worked even when the test tree made no connections.
            traced.Append("--follow-forks --seccomp-bpf -qq --trace=connect,exit_group --signal=none")
                  .AppendSwitchQuoted("--output", "=", traceFile.FullPath)
                  .Append("--")
                  .AppendQuoted(dotnetHost);

            foreach (IProcessArgument argument in dotnetArguments)
            {
                traced.Append(argument);
            }

            return traced;
        };

        // The CI workflow sets these too; setting them here gives a local run the same traffic as CI.
        settings.EnvironmentVariables["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        settings.EnvironmentVariables["TESTINGPLATFORM_TELEMETRY_OPTOUT"] = "1";
    }

    /// <summary>
    /// Reads the trace and throws when it shows a connection outside loopback, or cannot show that there was none.
    /// Reports a pass only if the traced command also completed successfully.
    /// </summary>
    public static void Verify(FilePath traceFile, string runName, CakeException? testFailure)
    {
        if (!File.Exists(traceFile.FullPath))
        {
            throw new InvalidOperationException($"Egress check for {runName}: strace wrote no trace file at {traceFile.FullPath}. {StraceGuidance}", testFailure);
        }

        var unexpected = new List<string>();
        int unixSocket = 0;
        int loopback = 0;
        bool hasTraceEvidence = false;

        foreach (string line in File.ReadLines(traceFile.FullPath))
        {
            switch (Classify(line, out string? description))
            {
                case ConnectKind.NotAConnect:
                    hasTraceEvidence = hasTraceEvidence || ProcessExitLine().IsMatch(line);
                    continue;
                case ConnectKind.Unix:
                    unixSocket++;
                    break;
                case ConnectKind.Loopback:
                    loopback++;
                    break;
                case ConnectKind.Unexpected:
                    unexpected.Add(description!);
                    break;
            }

            hasTraceEvidence = true;
        }

        if (!hasTraceEvidence)
        {
            throw new InvalidOperationException(
                $"Egress check for {runName}: {traceFile.FullPath} contains no recognizable connect() or process-exit records. {StraceGuidance}", testFailure);
        }

        if (unexpected.Count > 0)
        {
            string listed = string.Join(Environment.NewLine, unexpected.Take(MaxReportedConnections).Select(entry => $"  {entry}"));
            string more = unexpected.Count > MaxReportedConnections ? $"{Environment.NewLine}  ... and {unexpected.Count - MaxReportedConnections} more" : string.Empty;

            throw new InvalidOperationException(
                $"Egress check failed for {runName}: the test process tree made {unexpected.Count.ToString(CultureInfo.InvariantCulture)} connect() call(s) outside loopback. " +
                $"The functional tests may connect only to loopback (the emulators' published ports) and to Unix sockets (Docker).{Environment.NewLine}{listed}{more}{Environment.NewLine}Trace: {traceFile.FullPath}", testFailure);
        }

        if (testFailure is null)
        {
            ConsoleHelper.WriteSuccess($"Egress check passed for {runName}: 0 unexpected connections ({loopback.ToString(CultureInfo.InvariantCulture)} loopback, {unixSocket.ToString(CultureInfo.InvariantCulture)} Unix socket)");
        }
    }

    internal enum ConnectKind
    {
        NotAConnect,
        Other,
        Unix,
        Loopback,
        Unexpected,
    }

    /// <summary>
    /// Classifies one strace line. A connect() line carries its address even when strace splits it as "unfinished".
    /// </summary>
    internal static ConnectKind Classify(string line, out string? description)
    {
        description = null;
        Match connect = ConnectLine().Match(line);
        if (!connect.Success)
        {
            return ConnectKind.NotAConnect;
        }

        string family = connect.Groups["family"].Value;
        if (!string.Equals(family, "AF_INET", StringComparison.Ordinal) && !string.Equals(family, "AF_INET6", StringComparison.Ordinal))
        {
            // AF_UNIX is the Docker socket and the name service; AF_UNSPEC dissolves a UDP association. None leaves the machine.
            return string.Equals(family, "AF_UNIX", StringComparison.Ordinal) ? ConnectKind.Unix : ConnectKind.Other;
        }

        Match address = IpAddress().Match(line);
        if (address.Success && IPAddress.TryParse(address.Groups["address"].Value, out IPAddress? ip))
        {
            IPAddress effective = ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
            if (IPAddress.IsLoopback(effective))
            {
                return ConnectKind.Loopback;
            }

            description = $"pid {connect.Groups["pid"].Value}: {effective} port {address.Groups["port"].Value} ({family}){connect.Groups["result"].Value}";
            return ConnectKind.Unexpected;
        }

        // An IP connect whose address cannot be read is reported, not assumed to be loopback.
        description = $"unparsed: {line}";
        return ConnectKind.Unexpected;
    }

    [GeneratedRegex(@"^(?<pid>\d+)\s+connect\(\d+, \{sa_family=(?<family>AF_[A-Z0-9]+)[^}]*\}(?:, \d+\)(?<result> = .*))?", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ConnectLine();

    [GeneratedRegex(@"^\d+\s+exit_group\(-?\d+\)\s+= \?$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ProcessExitLine();

    [GeneratedRegex("""sin6?_port=htons\((?<port>\d+)\).*?(?:inet_addr\("(?<address>[^"]+)"\)|inet_pton\(AF_INET6, "(?<address>[^"]+)")""", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex IpAddress();
}
