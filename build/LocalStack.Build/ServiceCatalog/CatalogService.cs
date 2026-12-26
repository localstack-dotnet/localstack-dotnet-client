using System.Text.Json;

namespace LocalStack.Build.ServiceCatalog;

/// <summary>What the library says about one AWS service. The ledger never changes the name, the number or the service ID of a released one.</summary>
internal sealed record CatalogService(string Name, int Number, string ServiceId, string CliName, string Lifecycle, bool IsInLocalStack, bool IsInFloci)
{
    internal static CatalogService Read(JsonElement row)
    {
        JsonElement member = row.GetProperty("enum");
        JsonElement listings = row.GetProperty("listings");
        string? state = row.GetProperty("lifecycle").GetProperty("state").GetString();

        return new CatalogService(
            member.GetProperty("name").GetString()!,
            member.GetProperty("ordinal").GetInt32(),
            row.GetProperty("serviceId").GetString()!,
            row.GetProperty("cliName").GetString()!,
            state switch
            {
                "active" => "Active",
                "removedFromAwsSdk" => "RemovedFromAwsSdk",
                _ => throw new CakeException($"The generator does not know the lifecycle state '{state}'."),
            },
            listings.TryGetProperty("localstack-current", out _),
            listings.TryGetProperty("floci", out _));
    }
}
