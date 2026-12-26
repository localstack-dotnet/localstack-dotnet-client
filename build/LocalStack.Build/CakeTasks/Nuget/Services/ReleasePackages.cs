using System.IO.Compression;
using System.Xml.Linq;

namespace LocalStack.Build.CakeTasks.Nuget.Services;

/// <summary>Reads the packed files before a release and refuses them when they are not what the release asks for.</summary>
internal sealed class ReleasePackages(BuildContext context)
{
    /// <summary>Throws when a version, a file, a commit or the dependency between the two packages is wrong.</summary>
    internal void Check(string version, string commit)
    {
        CheckDeclaredVersions(version);
        CheckFiles(version);

        foreach (string packageId in context.PackageIdProjMap.Keys)
        {
            XElement metadata = ReadMetadata(packageId, version);
            CheckCommit(packageId, metadata, commit);

            if (string.Equals(packageId, BuildContext.LocalStackClientExtensionsProjName, StringComparison.Ordinal))
            {
                CheckClientDependency(metadata, version);
            }
        }
    }

    private static void CheckCommit(string packageId, XElement metadata, string commit)
    {
        string? packed = Descendant(metadata, "repository")?.Attribute("commit")?.Value;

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

    private void CheckDeclaredVersions(string version)
    {
        string release = version.Split('-')[0];

        foreach (string packageId in context.PackageIdProjMap.Keys)
        {
            string declared = context.GetDeclaredVersion(packageId);

            if (!string.Equals(declared, release, StringComparison.Ordinal))
            {
                throw new CakeException($"The release asks for {version}, and Directory.Build.props says {declared} for {packageId}.");
            }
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

    private XElement ReadMetadata(string packageId, string version)
    {
        IFile package = context.FileSystem.GetFile(Output.CombineWithFilePath($"{packageId}.{version}.nupkg"));
        using Stream stream = package.OpenRead();
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        ZipArchiveEntry manifest = archive.GetEntry($"{packageId}.nuspec") ?? throw new CakeException($"{package.Path} has no manifest for {packageId}.");
        using Stream content = manifest.Open();

        return XDocument.Load(content).Root!;
    }

    private DirectoryPath Output => context.MakeAbsolute(context.ArtifactOutput);
}
