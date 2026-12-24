using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LocalStack.Build.RepositoryChecks;

/// <summary>What the C# files under <c>tests/</c> check, on .NET and on .NET Framework.</summary>
internal sealed class TestInventory
{
    private readonly ILookup<string, TestMember> _helpers;
    private readonly ILookup<string, TestMember> _hooks;
    private readonly IReadOnlyList<TestTypes> _types;

    internal TestInventory(IReadOnlyList<SourceFile> files)
    {
        var members = new List<TestMember>();
        var types = new List<TestTypes>();
        foreach (var reading in TargetReading.All)
        {
            var classes = files.SelectMany(file => file.Parse(reading).DescendantNodes().OfType<ClassDeclarationSyntax>().Select(type => (File: file, Type: type))).ToArray();
            var methods = classes.SelectMany(static item => item.Type.Members.OfType<BaseMethodDeclarationSyntax>().Select(method => (item.File, Method: method))).ToArray();
            var lineages = new TestTypes([.. classes.Select(static item => item.Type)]);
            var helpers = new TestHelpers(methods.Select(static item => item.Method).OfType<MethodDeclarationSyntax>(), lineages);
            members.AddRange(methods.Select(item => TestMemberReader.Read(item.File, item.Method, helpers, reading))
                .Where(member => member.Role != TestRole.Test || lineages.Runs(ClassOf(member.Name))));
            members.AddRange(from item in classes
                             let tests = lineages.InheritsTestsFrom(item.Type)
                             where tests is not null
                             select TestMemberReader.ReadScenario(item.File, item.Type, tests, reading));
            types.Add(lineages);
        }

        _types = types;
        _helpers = members.Where(static member => member.Role == TestRole.Helper).ToLookup(static member => member.Name, StringComparer.Ordinal);
        _hooks = members.Where(static member => member.Role == TestRole.Hook).ToLookup(static member => ClassOf(member.Name), StringComparer.Ordinal);
        SwitchedOff = [.. members.Where(static member => member.IsSwitchedOff).DistinctBy(static member => member.Name, StringComparer.Ordinal)];
        Checking = members.Where(static member => !member.IsSwitchedOff && member.Role != TestRole.Hook && member.Checks.Count > 0)
            .ToLookup(static member => member.Name, StringComparer.Ordinal);
        TestCount = Checking.Count(static group => group.Any(static member => member.Role == TestRole.Test));
        if (TestCount == 0)
        {
            throw new InvalidDataException("No [Fact] or [Theory] was found under tests/; the check would pass without checking anything.");
        }
    }

    /// <summary>The number of test methods that run.</summary>
    internal int TestCount { get; }

    /// <summary>Every test that is switched off, and every method that skips without a condition.</summary>
    internal IReadOnlyList<TestMember> SwitchedOff { get; }

    /// <summary>The tests that run, the classes that inherit tests, and the helpers that assert for them, by name.</summary>
    internal ILookup<string, TestMember> Checking { get; }

    /// <summary>The members with a name, what runs before them, and every checking helper that these call.</summary>
    internal IReadOnlyCollection<TestMember> WithHelpers(string name)
    {
        var found = new HashSet<TestMember>(ReferenceEqualityComparer.Instance);
        var isHelper = Checking[name].All(static member => member.Role == TestRole.Helper);
        var open = new Queue<TestMember>(Checking[name].Concat(isHelper ? [] : HooksOf(ClassOf(name))));
        while (open.TryDequeue(out var member))
        {
            if (!found.Add(member))
            {
                continue;
            }

            foreach (var helper in member.Calls.SelectMany(call => _helpers[call]))
            {
                open.Enqueue(helper);
            }
        }

        return found;
    }

    private IEnumerable<TestMember> HooksOf(string type) =>
        _types.SelectMany(types => types.Lineage(type)).Distinct(StringComparer.Ordinal).SelectMany(current => _hooks[current]);

    private static string ClassOf(string name) => name.Split('.')[0];
}
