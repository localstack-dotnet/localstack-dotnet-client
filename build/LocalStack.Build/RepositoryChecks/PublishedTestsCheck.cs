using System.Globalization;
using System.Security.Cryptography;

namespace LocalStack.Build.RepositoryChecks;

/// <summary>
/// Every test of the latest stable release still exists with all its argument rows and assertions and without a new way
/// to skip it, or has a line in the list. A line says what the test became, holds the fingerprint of that, and gives the
/// reason. The same holds for a helper that asserts for the tests, and for a class that runs inherited tests on an emulator.
/// </summary>
internal static partial class PublishedTestsCheck
{
    private const string Removed = "removed";
    private const string NoFingerprint = "-";
    private const string SameInOtherWords = "When it checks the same in other words, say so in the reason.";

    /// <summary>The release that the list names. A preview is refused, because its tests are not published.</summary>
    internal static string ReadTag(CommittedList list) =>
        list.Comments.Select(static comment => TagLine().Match(comment)).SingleOrDefault(static match => match.Success)?.Groups["tag"].Value
            ?? throw new InvalidDataException($"{list.Path}: Published tests: write the tag of the latest stable release as one line '# Tag: v1.2.3'.");

    /// <summary>
    /// A newer stable release in the clone publishes more tests than the header protects. Package validation compares with
    /// the same release, so both move together.
    /// </summary>
    internal static IEnumerable<Finding> FindOtherRelease(CommittedList list, string packageBaseline, IEnumerable<string> tags)
    {
        var tag = ReadTag(list);
        if (VersionOf(tag) != Version.Parse(packageBaseline))
        {
            yield return new Finding(list.Path, 1, $"Published tests: the header names {tag}, and LocalStackPackageValidationBaselineVersion in Directory.Build.props is {packageBaseline}. Give both the latest stable release.");
        }

        var newest = tags.Where(static candidate => StableTag().IsMatch(candidate)).MaxBy(VersionOf);
        if (newest is not null && VersionOf(newest) > VersionOf(tag))
        {
            yield return new Finding(list.Path, 1, $"Published tests: the header names {tag}, and {newest} is released. Write '# Tag: {newest}' and delete every line below it.");
        }

        static Version VersionOf(string tag) => Version.Parse(tag.TrimStart('v'));
    }

    internal static IEnumerable<Finding> Find(TestInventory release, TestInventory today, CommittedList list)
    {
        var entries = list.Entries.ToLookup(static entry => entry.Fields[0], StringComparer.Ordinal);
        foreach (var name in release.Checking.Select(static group => group.Key).Order(StringComparer.Ordinal))
        {
            var difference = Difference(name, release, today);
            if (difference is not null && !entries.Contains(name))
            {
                yield return Unlisted(name, today.Checking[name].FirstOrDefault(), difference, release, today, list);
            }
            else if (difference is null)
            {
                foreach (var entry in entries[name])
                {
                    yield return new Finding(list.Path, entry.Line, $"Published tests: {name} is as it was in the release. Delete this line.");
                }
            }
        }

        foreach (var entry in entries.SelectMany(static group => group.Skip(1)))
        {
            yield return new Finding(list.Path, entry.Line, $"Published tests: {entry.Fields[0]} is listed twice. Write what became of it in one line.");
        }

        foreach (var entry in list.Entries)
        {
            if (Problem(entry, release, today) is { } problem)
            {
                yield return new Finding(list.Path, entry.Line, $"Published tests: {problem}");
            }
        }
    }

    private static Finding Unlisted(string name, TestMember? current, string difference, TestInventory release, TestInventory today, CommittedList list)
    {
        var line = string.Join('\t', name, current is null ? "<names today, or removed>" : name, current is null ? "<fingerprint, or ->" : Fingerprint([name], release, today), "<reason>");
        return new Finding(current?.File ?? list.Path, current?.Line ?? 1,
            $"Published tests: {name} {difference}. Restore it. Only the maintainer decides about removing, weakening or skipping it. {SameInOtherWords} A rename, other words, or a change after that decision needs this line in {list.Path}: {line}");
    }

    /// <summary>What the test of today lacks, or what can newly skip it. Null when it protects what it protected.</summary>
    private static string? Difference(string name, TestInventory release, TestInventory today)
    {
        if (!today.Checking.Contains(name))
        {
            return "is gone, renamed or switched off";
        }

        var lost = Missing(release.Checking[name].SelectMany(static member => member.Checks), today.Checking[name].SelectMany(static member => member.Checks));
        if (lost.Count > 0)
        {
            // One edit shows in both readings; count it once.
            var texts = lost.Select(static text => text.Replace(TargetReading.All[1].Label, string.Empty, StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).Count();
            return $"has lost {texts.ToString(CultureInfo.InvariantCulture)} of its argument rows and assertions, first: {lost[0]}";
        }

        var limits = Missing(today.WithHelpers(name).SelectMany(static member => member.Limits), release.WithHelpers(name).SelectMany(static member => member.Limits));
        return limits.Count > 0 ? $"can now end without its checks: {limits[0]}" : null;
    }

    private static string? Problem(CommittedEntry entry, TestInventory release, TestInventory today)
    {
        if (entry.Fields.Count != 4 || entry.Fields.Any(string.IsNullOrWhiteSpace) || entry.Fields[3] is ['<', ..])
        {
            return "write the name in the release, the names today or 'removed', the fingerprint or '-', and the reason in your own words, with TAB between them.";
        }

        var (name, names, fingerprint) = (entry.Fields[0], entry.Fields[1].Split(", "), entry.Fields[2]);
        if (!release.Checking.Contains(name))
        {
            return $"the release has no test {name}. Restore the name that this line stood for, or delete the line.";
        }

        if (names is [Removed])
        {
            return today.Checking.Contains(name) || fingerprint is not NoFingerprint
                ? $"{name} counts as removed. Write '{NoFingerprint}' as its fingerprint, and name the test here when it still exists."
                : null;
        }

        if (names.FirstOrDefault(current => !today.Checking.Contains(current)) is { } missing)
        {
            return $"{missing} is missing or switched off, and it stands for {name} of the release. Restore it, or write its new name here. Only the maintainer decides about removing it.";
        }

        var expected = Fingerprint(names, release, today);
        return string.Equals(fingerprint, expected, StringComparison.Ordinal)
            ? null
            : $"what {entry.Fields[1]} or its helpers check changed since this line was written. Restore it, or write the fingerprint {expected} here so that the review sees the change. Only the maintainer decides about weakening a published test. {SameInOtherWords}";
    }

    private static List<string> Missing(IEnumerable<string> expected, IEnumerable<string> actual)
    {
        var rest = actual.ToList();
        return [.. expected.Where(text => !rest.Remove(text))];
    }

    /// <summary>
    /// A short digest of everything the named tests and the helpers they call check, and of what can skip them, in an order
    /// that does not depend on the file. A helper that the release has too is left out: it is compared under its own name, so
    /// one edit gives one finding.
    /// </summary>
    private static string Fingerprint(string[] names, TestInventory release, TestInventory today)
    {
        var members = names.SelectMany(today.WithHelpers).Distinct().Where(member => names.Contains(member.Name, StringComparer.Ordinal) || !release.Checking.Contains(member.Name));
        var text = members.SelectMany(static member => member.Checks.Concat(member.Limits)).Order(StringComparer.Ordinal);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', text))))[..8];
    }

    [GeneratedRegex(@"^# Tag: (?<tag>v?[0-9]+\.[0-9]+\.[0-9]+)$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TagLine();

    [GeneratedRegex(@"^v?[0-9]+\.[0-9]+\.[0-9]+$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex StableTag();
}
