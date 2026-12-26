using System.Globalization;
using System.Text.Json.Nodes;

namespace LocalStack.Build.Clones;

/// <summary>
/// Runs the pinned jscpd over the hand-written C#. A folder fails on a copy that its list does not hold, on a line of the list
/// without a copy, above its ceiling, and when jscpd read no file.
/// </summary>
internal sealed class CloneGate(BuildContext context)
{
    internal const string DetectorFolder = "build/jscpd";

    private const string Detector = $"{DetectorFolder}/node_modules/jscpd/run-jscpd.js";
    private const string Reports = "artifacts/clones";

    /// <summary>Each ceiling is the measurement plus 0.25 points, rounded up to the next half. It only falls.</summary>
    private static readonly CloneScope[] Scopes = [new("src", Ceiling: null), new("build", 0.5), new("tests", 5.0)];

    /// <summary>A line of <c>using</c> and a guard of one line hold no logic, so they make no copy on their own.</summary>
    private static readonly string[] IgnoredCode =
    [
        @"(?m)^[ \t]*(global[ \t]+)?using[ \t]+(static[ \t]+)?([A-Za-z_][A-Za-z0-9_]*[ \t]*=[ \t]*)?[A-Za-z_][A-Za-z0-9_.]*[ \t]*;",
        @"(?m)^[ \t]*ArgumentNullException\.ThrowIfNull\([A-Za-z_][A-Za-z0-9_]*\);[ \t]*$",
    ];

    private readonly DirectoryPath _root = context.MakeAbsolute(context.SolutionRoot);

    /// <summary>Returns one line for each thing that is wrong.</summary>
    /// <param name="acceptAll">Writes the copies of today into the lists in place of comparing with them.</param>
    internal IReadOnlyList<string> Find(bool acceptAll)
    {
        if (!GetFile(Detector).Exists)
        {
            throw new CakeException($"The clone detector is not installed. Run: npm ci --prefix {DetectorFolder} --ignore-scripts");
        }

        return [.. Scopes.SelectMany(scope => Check(scope, acceptAll))];
    }

    private List<string> Check(CloneScope scope, bool acceptAll)
    {
        // jscpd takes a missing list for an empty one, and would blame every accepted copy.
        if (!acceptAll && !GetFile(scope.Accepted).Exists)
        {
            throw new CakeException($"The list {scope.Accepted} is missing. Restore it from git.");
        }

        var exitCode = Detect(scope, acceptAll, out var output);
        var report = Read($"{Reports}/{scope.Folder}/jscpd-report.json", $"jscpd wrote no report for {scope.Folder}/ (exit code {exitCode}): {output}");
        var total = report["statistics"]!["total"]!;
        var percentage = total["percentage"]!.GetValue<double>();
        context.Information(string.Create(CultureInfo.InvariantCulture, $"{scope.Folder}: {total["clones"]} copies, {percentage:0.00} % of the lines"));

        if (total["sources"]!.GetValue<int>() == 0)
        {
            return [$"{scope.Folder}/: jscpd read no file."];
        }

        if (acceptAll)
        {
            return [];
        }

        List<string> failures = [.. FindNew(scope, report), .. FindGone(scope)];

        if (percentage > scope.Ceiling)
        {
            failures.Add(string.Create(CultureInfo.InvariantCulture,
                                       $"{scope.Folder}/: {percentage:0.00} % of the lines are copies, and the ceiling is {scope.Ceiling} %. The ceiling only falls."));
        }

        if (failures.Count == 0 && exitCode != 0)
        {
            failures.Add($"{scope.Folder}/: jscpd ended with exit code {exitCode}: {output}");
        }

        return failures;
    }

    private int Detect(CloneScope scope, bool acceptAll, out string output)
    {
        var settings = $"{Reports}/{scope.Folder}.json";
        context.EnsureDirectoryExists(_root.Combine(Reports));
        GetFile(settings).WriteAllText(new JsonObject
        {
            ["ignore"] = new JsonArray("**/bin/**", "**/obj/**", "**/node_modules/**", "**/*.g.cs"),
            ["ignorePattern"] = new JsonArray([.. IgnoredCode.Select(pattern => JsonValue.Create(pattern))]),
            ["format"] = new JsonArray("csharp"),
            ["minTokens"] = 50,
            ["reporters"] = new JsonArray("json", "sarif"),
            ["output"] = $"{Reports}/{scope.Folder}",
        }.ToJsonString());

        var arguments = new ProcessArgumentBuilder().Append(Detector).Append(scope.Folder)
                                                    .Append("--config").Append(settings).Append("--fail-on-empty")
                                                    .Append("--baseline").Append(scope.Accepted)
                                                    .Append(acceptAll ? "--update-baseline" : "--fail-on-new-clones");
        var process = new ProcessSettings { Arguments = arguments, WorkingDirectory = _root, RedirectStandardOutput = true };
        var exitCode = context.StartProcess("node", process, out var lines);
        output = string.Join('\n', lines);

        return exitCode;
    }

    private static IEnumerable<string> FindNew(CloneScope scope, JsonNode report) =>
        report["duplicates"]!.AsArray().Where(copy => copy!["isNew"]!.GetValue<bool>())
                             .Select(copy => $"new copy: {Place(scope, copy!["firstFile"]!)} and {Place(scope, copy["secondFile"]!)}. Give the code one place.");

    private IEnumerable<string> FindGone(CloneScope scope)
    {
        var found = Read($"{Reports}/{scope.Folder}/jscpd-report.sarif", $"jscpd wrote no fingerprints for {scope.Folder}/.")["runs"]!.AsArray()
            .SelectMany(run => run!["results"]!.AsArray())
            .ToLookup(copy => copy!["partialFingerprints"]!["jscpdCloneHash/v1"]!.GetValue<string>(), StringComparer.Ordinal);

        return Read(scope.Accepted, $"{scope.Accepted} is empty.")["fingerprints"]!.AsObject()
            .Where(accepted => found[accepted.Key].Count() < accepted.Value!.GetValue<int>())
            .Select(accepted => $"{scope.Accepted}: the copy {accepted.Key} is gone. Run check-clones with --accept-clones true and commit the list.");
    }

    /// <summary>jscpd names a file from the folder that it reads.</summary>
    private static string Place(CloneScope scope, JsonNode file) =>
        $"{scope.Folder}/{file["name"]!.GetValue<string>().Replace('\\', '/')}:{file["start"]}-{file["end"]}";

    private JsonNode Read(string path, string whenMissing) =>
        (GetFile(path).Exists ? JsonNode.Parse(GetFile(path).ReadAllText()) : null) ?? throw new CakeException(whenMissing);

    private IFile GetFile(string path) => context.FileSystem.GetFile(_root.CombineWithFilePath(path));
}
