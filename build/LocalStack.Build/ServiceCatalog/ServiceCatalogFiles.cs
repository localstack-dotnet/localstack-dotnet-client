using System.Text.Json;
using Cake.Common.Security;

namespace LocalStack.Build.ServiceCatalog;

/// <summary>Reads the pinned ledger, and writes or checks the files that come from it.</summary>
internal sealed class ServiceCatalogFiles(BuildContext context)
{
    private const string LedgerPath = "catalog/ledger.json";
    private const string LockPath = "catalog/catalog.lock.json";

    private readonly DirectoryPath _root = context.MakeAbsolute(context.SolutionRoot);

    /// <summary>Returns the content of each generated file by its path from the root of the repository.</summary>
    internal IReadOnlyDictionary<string, string> Generate()
    {
        using JsonDocument lockFile = JsonDocument.Parse(Read(LockPath));
        JsonElement pin = lockFile.RootElement;
        var source = $"{pin.GetProperty("repository").GetString()} {pin.GetProperty("tag").GetString()}";
        string? expected = pin.GetProperty("files").GetProperty("ledger.json").GetString();
        string actual = context.CalculateFileHash(_root.CombineWithFilePath(LedgerPath), HashAlgorithm.SHA256).ToHex();

        if (!string.Equals(actual, expected, StringComparison.Ordinal))
        {
            throw new CakeException($"{LedgerPath} is not the file of {source}: its SHA-256 is {actual}. Download it again.");
        }

        using JsonDocument ledger = JsonDocument.Parse(Read(LedgerPath));
        string? schema = ledger.RootElement.GetProperty("schemaVersion").GetString();

        if (schema is null || !schema.StartsWith("1.", StringComparison.Ordinal))
        {
            throw new CakeException($"The ledger has schema {schema}, and the generator reads schema 1.");
        }

        CatalogService[] services = [.. ledger.RootElement.GetProperty("services").EnumerateArray().Select(CatalogService.Read)];

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["src/LocalStack.Client/Enums/AwsService.g.cs"] = ServiceCatalogCode.WriteEnum(services, source),
            ["src/LocalStack.Client/Enums/AwsServiceEndpointMetadata.g.cs"] = ServiceCatalogCode.WriteMetadata(services, source),
        };
    }

    internal string Read(string path)
    {
        using Stream stream = GetFile(path).OpenRead();
        using var reader = new StreamReader(stream);

        return reader.ReadToEnd();
    }

    internal void Write(string path, string content)
    {
        using Stream stream = GetFile(path).Open(FileMode.Create, FileAccess.Write, FileShare.None);
        using var writer = new StreamWriter(stream);
        writer.Write(content);
    }

    private IFile GetFile(string path) => context.FileSystem.GetFile(_root.CombineWithFilePath(path));
}
