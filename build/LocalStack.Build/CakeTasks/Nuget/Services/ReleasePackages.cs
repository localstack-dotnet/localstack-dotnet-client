using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace LocalStack.Build.CakeTasks.Nuget.Services;

/// <summary>Reads the packed files before a release and refuses them when they are not what the release asks for.</summary>
internal sealed class ReleasePackages(BuildContext context)
{
    /// <summary>Throws when a version, a file, a commit or the dependency between the two packages is wrong.</summary>
    internal async Task CheckAsync(string version, string commit)
    {
        CheckDeclaredVersion(version);
        CheckFiles(version);

        foreach (var packageId in context.PackageIdProjMap.Keys)
        {
            var metadata = await ReadMetadataAsync(packageId, version).ConfigureAwait(false);
            CheckIdentity(packageId, version, metadata);
            CheckCommit(packageId, metadata, commit);

            if (string.Equals(packageId, BuildContext.LocalStackClientExtensionsProjName, StringComparison.Ordinal))
            {
                CheckClientDependency(metadata, version);
            }
        }
    }

    private static void CheckIdentity(string packageId, string version, XElement metadata)
    {
        var packed = $"{Descendant(metadata, "id")?.Value} {Descendant(metadata, "version")?.Value}";

        if (!string.Equals(packed, $"{packageId} {version}", StringComparison.Ordinal))
        {
            throw new CakeException($"The file {packageId}.{version}.nupkg holds the package '{packed}'.");
        }
    }

    private static void CheckCommit(string packageId, XElement metadata, string commit)
    {
        var packed = Descendant(metadata, "repository")?.Attribute("commit")?.Value;

        if (!string.Equals(packed, commit, StringComparison.Ordinal))
        {
            throw new CakeException($"{packageId} was packed from the commit '{packed}', and the release asks for '{commit}'.");
        }
    }

    private static void CheckClientDependency(XElement metadata, string version)
    {
        string?[] needed = [.. Descendant(metadata, "dependencies")?.Elements().Select(ClientVersion) ?? []];

        if (needed.Length == 0 || needed.Any(found => !string.Equals(found, version, StringComparison.Ordinal)))
        {
            throw new CakeException($"{BuildContext.LocalStackClientExtensionsProjName} must need {BuildContext.LocalStackClientProjName} {version} on every " +
                                    $"framework. It needs: {string.Join(", ", needed.Select(found => $"'{found}'"))}.");
        }
    }

    private static string? ClientVersion(XElement group) =>
        group.Elements().FirstOrDefault(element => string.Equals(element.Attribute("id")?.Value, BuildContext.LocalStackClientProjName, StringComparison.Ordinal))
             ?.Attribute("version")?.Value;

    private static XElement? Descendant(XElement metadata, string name) =>
        metadata.Descendants().FirstOrDefault(element => string.Equals(element.Name.LocalName, name, StringComparison.Ordinal));

    private void CheckDeclaredVersion(string version)
    {
        var release = version.Split('-')[0];
        var declared = context.DeclaredPackageVersion;

        if (!string.Equals(declared, release, StringComparison.Ordinal))
        {
            throw new CakeException($"The release asks for {version}, and Directory.Build.props says {declared}.");
        }
    }

    private void CheckFiles(string version)
    {
        string[] expected = [.. context.PackageIdProjMap.Keys.Select(packageId => $"{packageId}.{version}.nupkg").Order(StringComparer.Ordinal)];
        string[] found = [.. context.GetFiles($"{Output}/*.nupkg").Select(file => file.GetFilename().FullPath).Order(StringComparer.Ordinal)];

        if (!expected.SequenceEqual(found, StringComparer.Ordinal))
        {
            throw new CakeException($"The release needs exactly {string.Join(" and ", expected)}. The folder has: {string.Join(", ", found)}.");
        }
    }

    private async Task<XElement> ReadMetadataAsync(string packageId, string version)
    {
        var package = context.FileSystem.GetFile(Output.CombineWithFilePath($"{packageId}.{version}.nupkg"));
        var stream = package.OpenRead();
        await using var openedStream = stream.ConfigureAwait(false);
        var archive = await ZipArchive.CreateAsync(stream, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding: null).ConfigureAwait(false);
        await using var openedArchive = archive.ConfigureAwait(false);
        var manifest = archive.GetEntry($"{packageId}.nuspec") ?? throw new CakeException($"{package.Path} has no manifest for {packageId}.");
        var content = await manifest.OpenAsync().ConfigureAwait(false);
        await using var openedContent = content.ConfigureAwait(false);
        var document = await XDocument.LoadAsync(content, LoadOptions.None, CancellationToken.None).ConfigureAwait(false);

        return document.Root!;
    }

    private DirectoryPath Output => context.MakeAbsolute(context.ArtifactOutput);
}
