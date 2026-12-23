using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LocalStack.Build.RepositoryChecks;

/// <summary>The classes under <c>tests/</c> by simple name, with the classes that they derive from.</summary>
internal sealed class TestTypes
{
    private readonly ILookup<string, string> _bases;
    private readonly HashSet<string> _withTests;
    private readonly HashSet<string> _running;

    internal TestTypes(IReadOnlyList<ClassDeclarationSyntax> classes)
    {
        _bases = classes.SelectMany(static type => BasesOf(type).Select(name => (Type: type.Identifier.ValueText, Base: name)))
            .ToLookup(static pair => pair.Type, static pair => pair.Base, StringComparer.Ordinal);
        _withTests = classes.Where(static type => type.Members.OfType<MethodDeclarationSyntax>().Any(TestMemberReader.IsTest))
            .Select(static type => type.Identifier.ValueText).ToHashSet(StringComparer.Ordinal);
        _running = classes.Where(static type => !type.Modifiers.Any(SyntaxKind.AbstractKeyword))
            .SelectMany(type => Lineage(type.Identifier.ValueText)).ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Whether the tests of the class run: the class, or one that derives from it, is not abstract.</summary>
    internal bool Runs(string type) => _running.Contains(type);

    /// <summary>The class itself first, then what it derives from.</summary>
    internal IEnumerable<string> Lineage(string type)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var open = new Queue<string>([type]);
        while (open.TryDequeue(out var current))
        {
            if (!seen.Add(current))
            {
                continue;
            }

            yield return current;
            foreach (var parent in _bases[current])
            {
                open.Enqueue(parent);
            }
        }
    }

    /// <summary>The class whose tests this one inherits, or null when it inherits none or cannot run them.</summary>
    internal string? InheritsTestsFrom(ClassDeclarationSyntax type) =>
        type.Modifiers.Any(SyntaxKind.AbstractKeyword) ? null : Lineage(type.Identifier.ValueText).Skip(1).FirstOrDefault(_withTests.Contains);

    private static IEnumerable<string> BasesOf(ClassDeclarationSyntax type) =>
        type.BaseList?.Types.Select(static candidate => TestHelpers.LastNameOf(candidate.Type)).OfType<string>() ?? [];
}
