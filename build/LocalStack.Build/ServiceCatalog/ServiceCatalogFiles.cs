using System.Text.Json;
using Cake.Common.Security;

namespace LocalStack.Build.ServiceCatalog;

/// <summary>Reads the pinned ledger, and writes or checks the files that come from it.</summary>
internal sealed class ServiceCatalogFiles(BuildContext context)
{
    private const string LedgerPath = "catalog/ledger.json";
    private const string LockPath = "catalog/catalog.lock.json";
    private const string EnumPath = "src/LocalStack.Client/Enums/AwsService.g.cs";
    private const string MetadataPath = "src/LocalStack.Client/Enums/AwsServiceEndpointMetadata.g.cs";

    /// <summary>The files that come from the ledger. No other file of the source may look generated.</summary>
    internal static readonly string[] GeneratedPaths = [EnumPath, MetadataPath];

    private readonly DirectoryPath _root = context.MakeAbsolute(context.SolutionRoot);

    /// <summary>Returns the content of each generated file by its path from the root of the repository.</summary>
    internal IReadOnlyDictionary<string, string> Generate()
    {
        using var lockFile = JsonDocument.Parse(Read(LockPath));
        var pin = lockFile.RootElement;
        var source = $"{pin.GetProperty("repository").GetString()} {pin.GetProperty("tag").GetString()}";
        var expected = pin.GetProperty("files").GetProperty("ledger.json").GetString();
        var actual = context.CalculateFileHash(_root.CombineWithFilePath(LedgerPath), HashAlgorithm.SHA256).ToHex();

        if (!string.Equals(actual, expected, StringComparison.Ordinal))
        {
            throw new CakeException($"{LedgerPath} is not the file of {source}: its SHA-256 is {actual}. Download it again.");
        }

        using var ledger = JsonDocument.Parse(Read(LedgerPath));
        var pinnedSchema = pin.GetProperty("schemaVersion").GetString();
        var schema = ledger.RootElement.GetProperty("schemaVersion").GetString();

        if (schema?.StartsWith("1.", StringComparison.Ordinal) != true || !string.Equals(schema, pinnedSchema, StringComparison.Ordinal))
        {
            throw new CakeException($"The ledger has schema {schema}. {LockPath} names {pinnedSchema}, and the generator reads schema 1.");
        }

        CatalogService[] services = [.. ledger.RootElement.GetProperty("services").EnumerateArray().Select(CatalogService.Read)];

        return new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [EnumPath] = ServiceCatalogCode.WriteEnum(services, source),
            [MetadataPath] = ServiceCatalogCode.WriteMetadata(services, source),
        };
    }

    internal string Read(string path) => GetFile(path).ReadAllText();

    internal void Write(string path, string content) => GetFile(path).WriteAllText(content);

    private IFile GetFile(string path) => context.FileSystem.GetFile(_root.CombineWithFilePath(path));
}
