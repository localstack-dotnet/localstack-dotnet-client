namespace LocalStack.Build.RepositoryChecks;

/// <summary>
/// A committed list of what a check accepts today: one entry a line, with TAB between its fields.
/// Lines that start with <c>#</c> are comments.
/// </summary>
internal sealed class CommittedList(string path, string text)
{
    internal string Path { get; } = path;

    internal IReadOnlyList<CommittedEntry> Entries { get; } =
    [
        .. Lines(text).Where(static line => line.Text is not ([] or ['#', ..])).Select(static line => new CommittedEntry(line.Number, line.Text.Split('\t'))),
    ];

    internal IReadOnlyList<string> Comments { get; } = [.. Lines(text).Where(static line => line.Text is ['#', ..]).Select(static line => line.Text)];

    private static IEnumerable<(int Number, string Text)> Lines(string text) =>
        text.Split('\n').Select(static (line, index) => (index + 1, line.TrimEnd('\r')));
}
