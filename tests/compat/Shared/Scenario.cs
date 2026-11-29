using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace LocalStack.Client.Compat.Harness;

/// <summary>One expanded scenario: a service, a creation path and the session inputs. Both harnesses expand the same file.</summary>
internal sealed class Scenario
{
    private Scenario(JsonElement group, string serviceId, string path)
    {
        Group = group.GetProperty("id").GetString()!;
        Row = group.GetProperty("row").GetString()!;
        ServiceId = serviceId;
        Path = path;
        UseServiceUrl = Optional(group, "serviceUrl")?.GetBoolean() ?? false;
        RegionName = Optional(group, "region")?.GetString() ?? "eu-central-1";
        UseSsl = Optional(group, "useSsl")?.GetBoolean() ?? false;
        UseLegacyPorts = Optional(group, "useLegacyPorts")?.GetString() ?? "false";
        Action = Optional(group, "action")?.GetString() ?? ScenarioActions.None;
        Observe = Optional(group, "observe")?.GetString() ?? "endpoint";
    }

    public string Id => string.Join("/", Group, Path, ServiceId);

    public string Group { get; }

    /// <summary>The behavior-table row the scenario exercises, the key into the comparer's expected differences.</summary>
    public string Row { get; }

    public string ServiceId { get; }

    public string Path { get; }

    /// <summary>Service-URL mode: 3.0 passes <c>useServiceUrl: true</c>; 3.1 sets <c>UseServiceUrl</c> in configuration.</summary>
    public bool UseServiceUrl { get; }

    /// <summary>The session's <c>RegionName</c>; empty for a blank region.</summary>
    public string RegionName { get; }

    public bool UseSsl { get; }

    /// <summary>The raw <c>UseLegacyPorts</c> value; dependency-injection scenarios bind it as configuration text.</summary>
    public string UseLegacyPorts { get; }

    public string Action { get; }

    /// <summary><c>endpoint</c> (configuration plus endpoint resolution), <c>request</c> (a captured request) or <c>metadata</c>.</summary>
    public string Observe { get; }

    public bool LegacyPortsFlag => bool.Parse(UseLegacyPorts);

    /// <summary>Expands every group of the scenario file; <c>@catalog</c> stands for the 3.0.0 catalog the file lists.</summary>
    public static IReadOnlyList<Scenario> Expand(JsonElement file)
    {
        string[] catalog = Strings(file.GetProperty("catalog"));
        var known = new HashSet<string>(catalog, StringComparer.Ordinal) { "@catalog" };
        var scenarios = new List<Scenario>();
        foreach (JsonElement group in file.GetProperty("groups").EnumerateArray())
        {
            string[] services = Strings(group.GetProperty("services"));
            HashSet<string> excluded = new(Optional(group, "exclude") is { } exclude ? Strings(exclude) : [], StringComparer.Ordinal);
            // A typo must fail here: an unknown ID would give "no client" in both harnesses and compare equal.
            string? unknown = services.Concat(excluded).FirstOrDefault(service => !known.Contains(service));
            if (unknown is not null)
            {
                throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture,
                    "Scenario group {0} names the service ID '{1}', which the 3.0.0 catalog in the scenario file does not list.", group.GetProperty("id").GetString(), unknown));
            }

            IEnumerable<string> serviceIds = services.SelectMany(service => string.Equals(service, "@catalog", StringComparison.Ordinal) ? catalog : [service])
                                                     .Where(service => !excluded.Contains(service));
            foreach (string path in Strings(group.GetProperty("paths")))
            {
                scenarios.AddRange(serviceIds.Select(serviceId => new Scenario(group, serviceId, path)));
            }
        }

        string? duplicate = scenarios.GroupBy(scenario => scenario.Id, StringComparer.Ordinal).FirstOrDefault(ids => ids.Count() > 1)?.Key;

        return duplicate is null
            ? scenarios
            : throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture, "The scenario file expands to the scenario ID {0} twice.", duplicate));
    }

    public static string[] Strings(JsonElement array) => [.. array.EnumerateArray().Select(item => item.GetString()!)];

    private static JsonElement? Optional(JsonElement element, string name) => element.TryGetProperty(name, out JsonElement value) ? value : null;
}
