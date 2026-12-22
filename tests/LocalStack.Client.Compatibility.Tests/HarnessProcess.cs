using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>Runs one compatibility harness as a child process in an environment free of ambient AWS settings.</summary>
/// <remarks>
/// Every inherited <c>AWS_*</c> variable is removed by name; no value is read. The child then gets empty AWS config and
/// credentials files, <c>AWS_EC2_METADATA_DISABLED</c> so no SDK default looks up instance metadata, and both telemetry
/// opt-outs. The harness itself stops every request before it is sent.
/// </remarks>
internal static class HarnessProcess
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    /// <summary>The built harness for this assembly's target framework, recorded by the project file.</summary>
    public static string HarnessPath(string harnessName) => Metadata(harnessName);

    public static HarnessRun Run(string harnessName, string scenarioFile, string workDirectory)
    {
        var configFile = Path.Combine(workDirectory, "empty-aws-config");
        var credentialsFile = Path.Combine(workDirectory, "empty-aws-credentials");
        File.Create(configFile).Dispose();
        File.Create(credentialsFile).Dispose();
        try
        {
            return Start(harnessName, scenarioFile, workDirectory, configFile, credentialsFile);
        }
        finally
        {
            File.Delete(configFile);
            File.Delete(credentialsFile);
        }
    }

    private static HarnessRun Start(string harnessName, string scenarioFile, string workDirectory, string configFile, string credentialsFile)
    {
        var outputFile = Path.Combine(workDirectory, harnessName + ".json");

        var startInfo = new ProcessStartInfo(Executable(HarnessPath(harnessName)))
        {
            Arguments = Quote(scenarioFile) + " " + Quote(outputFile),
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = workDirectory,
        };
        foreach (var name in startInfo.Environment.Keys.Where(IsAwsVariable).ToList())
        {
            startInfo.Environment.Remove(name);
        }

        startInfo.Environment["AWS_CONFIG_FILE"] = configFile;
        startInfo.Environment["AWS_SHARED_CREDENTIALS_FILE"] = credentialsFile;
        startInfo.Environment["AWS_EC2_METADATA_DISABLED"] = "true";
        startInfo.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        startInfo.Environment["TESTINGPLATFORM_TELEMETRY_OPTOUT"] = "1";

        var error = new StringBuilder();
        using var process = new Process { StartInfo = startInfo };
        process.ErrorDataReceived += (_, line) => error.AppendLine(line.Data);
        process.Start();
        process.BeginErrorReadLine();
        if (!process.WaitForExit((int)Timeout.TotalMilliseconds))
        {
            process.Kill();
            throw new TimeoutException($"{harnessName} did not finish within {Timeout.TotalMinutes.ToString(CultureInfo.InvariantCulture)} minutes.");
        }

        // The parameterless overload also waits for the redirected error stream to drain.
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"{harnessName} exited with code {process.ExitCode.ToString(CultureInfo.InvariantCulture)}: {Bounded(error.ToString())}");
        }

        return HarnessRun.Read(outputFile);
    }

    public static string TargetFramework => Metadata("TargetFramework");

    private static string Metadata(string key) =>
        typeof(HarnessProcess).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                              .FirstOrDefault(attribute => string.Equals(attribute.Key, key, StringComparison.Ordinal))?.Value
        ?? throw new InvalidOperationException($"The test assembly records no {key}; build the project file, not the source alone.");

    /// <summary>The results directory Microsoft.Testing.Platform was given, else the project's <c>TestResults</c> folder.</summary>
    public static string ResultsDirectory()
    {
        var arguments = Environment.GetCommandLineArgs();
        var index = Array.IndexOf(arguments, "--results-directory");

        return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : Metadata("DefaultResultsDirectory");
    }

    /// <summary>On .NET the build output is the managed DLL; the SDK writes a native launcher beside it.</summary>
    private static string Executable(string targetPath)
    {
        if (!targetPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
        {
            return targetPath;
        }

        return Path.ChangeExtension(targetPath, Path.DirectorySeparatorChar == '\\' ? ".exe" : null);
    }

    private static bool IsAwsVariable(string name) => name.StartsWith("AWS_", StringComparison.OrdinalIgnoreCase);

    private static string Quote(string argument) => "\"" + argument + "\"";

    private static string Bounded(string text) => text.Length <= 4000 ? text : text.Remove(4000) + "…";
}
