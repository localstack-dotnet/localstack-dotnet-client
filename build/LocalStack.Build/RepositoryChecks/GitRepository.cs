using System.Diagnostics;
using System.Threading.Tasks;

namespace LocalStack.Build.RepositoryChecks;

/// <summary>Reads the files that Git knows, as they are on disk and as a tag has them.</summary>
internal sealed class GitRepository(string git, string root)
{
    /// <summary>The tracked files and the new ones that are not ignored.</summary>
    internal async Task<IReadOnlyList<SourceFile>> ReadWorkingTreeAsync(string folder)
    {
        var files = new List<SourceFile>();
        foreach (var path in CSharpFiles(await RunAsync("ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", folder).ConfigureAwait(false)))
        {
            var fullPath = System.IO.Path.Combine(root, path);
            if (File.Exists(fullPath))
            {
                files.Add(new SourceFile(path, await File.ReadAllTextAsync(fullPath).ConfigureAwait(false)));
            }
        }

        return files;
    }

    internal async Task<IReadOnlyList<SourceFile>> ReadTagAsync(string tag, string folder)
    {
        if (!(await ReadTagsAsync().ConfigureAwait(false)).Contains(tag, StringComparer.Ordinal))
        {
            throw new InvalidDataException($"This clone has no tag {tag}, so the published tests cannot be compared. Run 'git fetch <remote> tag {tag}' with the remote of localstack-dotnet/localstack-dotnet-client.");
        }

        var files = new List<SourceFile>();
        foreach (var path in CSharpFiles(await RunAsync("ls-tree", "-r", "-z", "--name-only", tag, "--", folder).ConfigureAwait(false)))
        {
            files.Add(new SourceFile(path, await RunAsync("show", $"{tag}:{path}").ConfigureAwait(false)));
        }

        return files;
    }

    internal async Task<IReadOnlyList<string>> ReadTagsAsync() =>
        (await RunAsync("tag", "--list").ConfigureAwait(false)).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static IEnumerable<string> CSharpFiles(string listing) =>
        listing.Split('\0', StringSplitOptions.RemoveEmptyEntries).Where(static path => path.EndsWith(".cs", StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);

    private async Task<string> RunAsync(params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(git, arguments)
        {
            WorkingDirectory = root,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        using var process = Process.Start(startInfo) ?? throw new InvalidOperationException($"Could not start '{git}'.");
        var error = process.StandardError.ReadToEndAsync();
        var output = await process.StandardOutput.ReadToEndAsync().ConfigureAwait(false);
        var message = await error.ConfigureAwait(false);
        await process.WaitForExitAsync().ConfigureAwait(false);

        return process.ExitCode == 0
            ? output
            : throw new InvalidOperationException($"'git {string.Join(' ', arguments)}' exited with code {process.ExitCode.ToString(System.Globalization.CultureInfo.InvariantCulture)}: {message}");
    }
}
