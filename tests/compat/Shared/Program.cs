using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Amazon;
using Amazon.Runtime;

namespace LocalStack.Client.Compat.Harness;

/// <summary>
/// Runs every scenario of the shared scenario file against this harness's LocalStack.Client version and writes one JSON
/// document of observations. Arguments: the scenario file and the output file.
/// </summary>
/// <remarks>
/// The comparer test starts the process with every <c>AWS_*</c> variable removed and empty AWS profile files. No request
/// leaves the process: <see cref="RequestCapture" /> stops each one before the HTTP handler.
/// </remarks>
internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        if (args.Length != 2)
        {
            await Console.Error.WriteLineAsync("Usage: <scenario file> <output file>").ConfigureAwait(false);
            return 2;
        }

        using FileStream scenarioStream = File.OpenRead(args[0]);
        using JsonDocument file = await JsonDocument.ParseAsync(scenarioStream).ConfigureAwait(false);
        string? catalogMismatch = CatalogMismatch(file.RootElement);
        if (catalogMismatch is not null)
        {
            await Console.Error.WriteLineAsync(catalogMismatch).ConfigureAwait(false);
            return 3;
        }

        RequestCapture.Install();
        IReadOnlyDictionary<string, ClientTypes> clients = ClientCatalog.Discover();
        IReadOnlyList<Scenario> scenarios = Scenario.Expand(file.RootElement);

        using var output = new FileStream(args[1], FileMode.Create, FileAccess.Write);
        using var writer = new Utf8JsonWriter(output, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject();
        WriteVersions(writer);
        writer.WriteStartArray("scenarios");
        List<string> faults = await WriteScenariosAsync(writer, scenarios, clients).ConfigureAwait(false);
        writer.WriteEndArray();
        writer.WriteEndObject();
        if (faults.Count == 0)
        {
            return 0;
        }

        await Console.Error.WriteLineAsync($"{faults.Count} scenario(s) hit a harness fault:").ConfigureAwait(false);
        foreach (string fault in faults.Take(20))
        {
            await Console.Error.WriteLineAsync(fault).ConfigureAwait(false);
        }

        return 4;
    }

    /// <summary>Runs every scenario and writes its observations; returns the scenarios that hit a harness fault.</summary>
    private static async Task<List<string>> WriteScenariosAsync(Utf8JsonWriter writer, IReadOnlyList<Scenario> scenarios, IReadOnlyDictionary<string, ClientTypes> clients)
    {
        var faults = new List<string>();
        foreach (Scenario scenario in scenarios)
        {
            var observations = new SortedDictionary<string, string>(StringComparer.Ordinal);
            string? fault = await RunAsync(scenario, clients, observations, CancellationToken.None).ConfigureAwait(false);
            if (fault is not null)
            {
                faults.Add(scenario.Id + ": " + fault);
                continue;
            }

            writer.WriteStartObject();
            writer.WriteString("id", scenario.Id);
            writer.WriteString("row", scenario.Row);
            writer.WriteStartObject("observations");
            foreach (KeyValuePair<string, string> observation in observations)
            {
                writer.WriteString(observation.Key, observation.Value);
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        return faults;
    }

    /// <summary>Runs one scenario into <paramref name="observations" />; returns a harness fault, or null.</summary>
    private static async Task<string?> RunAsync(Scenario scenario, IReadOnlyDictionary<string, ClientTypes> clients, SortedDictionary<string, string> observations,
                                                CancellationToken cancellationToken)
    {
        if (string.Equals(scenario.Path, CreationPaths.Metadata, StringComparison.Ordinal))
        {
            LibraryAdapter.AddMetadata(observations, scenario.ServiceId);
            return null;
        }

        if (!clients.TryGetValue(scenario.ServiceId, out ClientTypes? types))
        {
            observations["creation"] = "no AWS SDK client has this service ID";
            return null;
        }

        using AmazonServiceClient? client = TryCreate(scenario, types, observations);
        if (client is not null)
        {
            if (string.Equals(scenario.Action, ScenarioActions.SetClientRegion, StringComparison.Ordinal) ||
                string.Equals(scenario.Action, ScenarioActions.AssignRegionEndpoint, StringComparison.Ordinal))
            {
                observations["action"] = ChangeRegion(client, scenario.Action);
            }

            if (string.Equals(scenario.Observe, "request", StringComparison.Ordinal))
            {
                string? fault = await Operations.CaptureAsync(observations, client, scenario.Action, cancellationToken).ConfigureAwait(false);
                if (fault is not null)
                {
                    return fault;
                }
            }
            else
            {
                Observation.AddEndpoint(observations, client);
            }

            if (string.Equals(scenario.Action, ScenarioActions.Presign, StringComparison.Ordinal))
            {
                Observation.AddPresignedUrl(observations, client);
            }

            Observation.AddConfig(observations, client.Config);
        }

        return null;
    }

    private static AmazonServiceClient? TryCreate(Scenario scenario, ClientTypes types, SortedDictionary<string, string> observations)
    {
        try
        {
            AmazonServiceClient client = LibraryAdapter.CreateClient(scenario, types);
            observations["creation"] = "ok";
            return client;
        }
        catch (Exception exception)
        {
            observations["creation"] = Observation.Describe(exception);
            return null;
        }
    }

    private static string ChangeRegion(AmazonServiceClient client, string action)
    {
        try
        {
            if (string.Equals(action, ScenarioActions.SetClientRegion, StringComparison.Ordinal))
            {
                LibraryAdapter.ChangeClientRegion(client, ScenarioActions.NewRegion);
            }
            else
            {
                ((ClientConfig)client.Config).RegionEndpoint = RegionEndpoint.GetBySystemName(ScenarioActions.NewRegion);
            }

            return "ok";
        }
        catch (Exception exception)
        {
            return Observation.Describe(exception);
        }
    }

    /// <summary>The scenario file lists the 3.0.0 catalog; the 3.0 harness checks it against the package it runs.</summary>
    private static string? CatalogMismatch(JsonElement file)
    {
#if LOCALSTACK_CLIENT_V30
        string[] listed = Scenario.Strings(file.GetProperty("catalog"));
        string[] missing = [.. LibraryAdapter.CatalogServiceIds.Except(listed, StringComparer.Ordinal)];
        string[] extra = [.. listed.Except(LibraryAdapter.CatalogServiceIds, StringComparer.Ordinal)];

        return missing.Length == 0 && extra.Length == 0
            ? null
            : $"The scenario file's catalog differs from LocalStack.Client 3.0.0: missing [{string.Join(", ", missing)}], not in 3.0.0 [{string.Join(", ", extra)}].";
#else
        return file.ValueKind == JsonValueKind.Object ? null : "The scenario file is not a JSON object.";
#endif
    }

    private static void WriteVersions(Utf8JsonWriter writer)
    {
        writer.WriteStartObject("versions");
        writer.WriteString("localStackClient", InformationalVersion(typeof(LocalStack.Client.Session).Assembly));
        writer.WriteString("localStackClientExtensions", InformationalVersion(typeof(LocalStack.Client.Extensions.ServiceCollectionExtensions).Assembly));
        writer.WriteString("awsSdkCore", FileVersion(typeof(AmazonServiceClient).Assembly));
        writer.WriteString("awsSdkSetup", FileVersion(typeof(Amazon.Extensions.NETCore.Setup.AWSOptions).Assembly));
        writer.WriteString("awsSdkServices", ServiceAssemblyVersions());
        writer.WriteString("framework", RuntimeInformation.FrameworkDescription);
        writer.WriteString("targetFramework", AppDomain.CurrentDomain.SetupInformation.TargetFrameworkName ?? Observation.None);
        writer.WriteEndObject();
    }

    // One string, so the comparer sees any service package that differs between the harnesses.
    private static string ServiceAssemblyVersions() =>
        string.Join(";", AppDomain.CurrentDomain.GetAssemblies()
                                  .Where(assembly => assembly.GetName().Name!.StartsWith("AWSSDK.", StringComparison.Ordinal))
                                  .Select(assembly => assembly.GetName().Name + "=" + FileVersion(assembly))
                                  .OrderBy(entry => entry, StringComparer.Ordinal));

    private static string InformationalVersion(Assembly assembly) =>
        assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? Observation.None;

    private static string FileVersion(Assembly assembly) => FileVersionInfo.GetVersionInfo(assembly.Location).FileVersion ?? Observation.None;
}
