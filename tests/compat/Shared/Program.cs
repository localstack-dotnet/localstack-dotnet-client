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
        foreach (Scenario scenario in scenarios)
        {
            SortedDictionary<string, string> observations = await RunAsync(scenario, clients, CancellationToken.None).ConfigureAwait(false);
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

        writer.WriteEndArray();
        writer.WriteEndObject();

        return 0;
    }

    private static async Task<SortedDictionary<string, string>> RunAsync(Scenario scenario, IReadOnlyDictionary<string, ClientTypes> clients, CancellationToken cancellationToken)
    {
        var observations = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (string.Equals(scenario.Path, CreationPaths.Metadata, StringComparison.Ordinal))
        {
            LibraryAdapter.AddMetadata(observations, scenario.ServiceId);
            return observations;
        }

        if (!clients.TryGetValue(scenario.ServiceId, out ClientTypes? types))
        {
            observations["creation"] = "no AWS SDK client has this service ID";
            return observations;
        }

        using AmazonServiceClient? client = TryCreate(scenario, types, observations);
        if (client is not null)
        {
            if (string.Equals(scenario.Action, ScenarioActions.SetClientRegion, StringComparison.Ordinal))
            {
                observations["action"] = SetClientRegion(client);
            }

            if (string.Equals(scenario.Observe, "request", StringComparison.Ordinal))
            {
                await Operations.CaptureAsync(observations, client, scenario.Action, cancellationToken).ConfigureAwait(false);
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

        return observations;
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

    private static string SetClientRegion(AmazonServiceClient client)
    {
        try
        {
            LibraryAdapter.ChangeClientRegion(client, ScenarioActions.NewRegion);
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
