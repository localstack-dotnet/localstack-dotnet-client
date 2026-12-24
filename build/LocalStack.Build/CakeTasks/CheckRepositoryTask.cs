using System.Threading.Tasks;
using LocalStack.Build.RepositoryChecks;

namespace LocalStack.Build;

[TaskName("check-repository")]
#pragma warning disable CA1515 // Cake Frosting discovers tasks using Assembly.GetExportedTypes().
public sealed class CheckRepositoryTask : AsyncFrostingTask<BuildContext>
#pragma warning restore CA1515
{
    private const string Tests = "tests";
    private const string PublishedTests = "build/LocalStack.Build/RepositoryChecks/published-tests.txt";

    public override async Task RunAsync(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var root = context.MakeAbsolute(context.SolutionRoot).FullPath;
        var git = context.Tools.Resolve("git") ?? context.Tools.Resolve("git.exe") ?? throw new InvalidOperationException("Git is not on PATH.");
        var repository = new GitRepository(git.FullPath, root);
        var list = new CommittedList(PublishedTests, await File.ReadAllTextAsync(System.IO.Path.Combine(root, PublishedTests)).ConfigureAwait(false));

        var files = await repository.ReadWorkingTreeAsync(Tests).ConfigureAwait(false);
        var today = new TestInventory(files);
        var release = new TestInventory(await repository.ReadTagAsync(PublishedTestsCheck.ReadTag(list), Tests).ConfigureAwait(false));

        Finding[] findings =
        [
            .. UnreadableFilesCheck.Find(files),
            .. SwitchedOffTestsCheck.Find(today),
            .. PublishedTestsCheck.FindOtherRelease(list, context.PackageValidationBaselineVersion, await repository.ReadTagsAsync().ConfigureAwait(false)),
            .. PublishedTestsCheck.Find(release, today, list),
        ];
        foreach (var finding in findings)
        {
            context.Error(finding.ToString());
        }

        context.Information($"Repository checks: {findings.Length} findings in {files.Count} files with {today.TestCount} tests; the release has {release.TestCount}.");
        if (findings.Length > 0)
        {
            throw new CakeException("The repository checks found problems; each line above names the file and the fix.");
        }
    }
}
