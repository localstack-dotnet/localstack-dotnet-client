using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LocalStack.Build.RepositoryChecks;

/// <summary>
/// Reads what a method checks, and how it can end without that, as text that two versions of a file can be compared by. An
/// assertion is an outermost call chain in which a name begins with <c>Assert</c>, that verifies a mock, or that calls a
/// helper which asserts. Its text starts with the conditions it stands under.
/// </summary>
internal static class TestMemberReader
{
    private const string Skip = "Skip";

    internal static TestMember Read(SourceFile file, BaseMethodDeclarationSyntax method, TestHelpers helpers, TargetReading reading)
    {
        var role = RoleOf(method);
        var skips = Calls(method).Where(IsSkip).ToArray();
        var attributes = role == TestRole.Test ? Attributes(method).Where(static attribute => IsTestAttribute(attribute) || IsRow(attribute)).ToArray() : [];
        var isSwitchedOff = skips.Any(call => IsUnconditional(call, method)) || attributes.Any(IsSwitchedOff);
        var assertions = Assertions(method, helpers).ToArray();
        string[] checks = [.. attributes.Where(IsRow).Select(TextOf), .. assertions.Select(call => WithConditions(call, method))];
        var returns = role == TestRole.Hook ? [] : EarlyReturns(method).Where(statement => assertions.Any(call => call.SpanStart > statement.SpanStart));
        string[] limits = [.. skips.Concat<SyntaxNode>(returns).Select(node => WithConditions(node, method)), .. attributes.Where(CanSkip).Select(TextOf)];
        return new TestMember(file.Path, SourceFile.LineOf(method.ParameterList), TestHelpers.NameOf(method), role, isSwitchedOff,
            Label(reading, role == TestRole.Test ? ["the test itself", .. checks] : checks), Label(reading, limits),
            [.. Calls(method).SelectMany(call => helpers.Resolve(call, TestHelpers.TypeOf(method))).Distinct(StringComparer.Ordinal)]);
    }

    /// <summary>A class that runs the tests of <paramref name="tests" />, with the emulator that its collection gives it.</summary>
    internal static TestMember ReadScenario(SourceFile file, ClassDeclarationSyntax type, string tests, TargetReading reading) =>
        new(file.Path, SourceFile.LineOf(type.Identifier), type.Identifier.ValueText, TestRole.Scenario, IsSwitchedOff: false,
            Label(reading, [$"the tests of {tests}", .. Attributes(type).Where(static attribute => NameOf(attribute) is "Collection").Select(TextOf)]), [], []);

    private static string[] Label(TargetReading reading, IEnumerable<string> texts) => [.. texts.Select(text => reading.Label + text)];

    private static TestRole RoleOf(BaseMethodDeclarationSyntax method) => method switch
    {
        MethodDeclarationSyntax candidate when IsTest(candidate) => TestRole.Test,
        ConstructorDeclarationSyntax or MethodDeclarationSyntax { Identifier.ValueText: "InitializeAsync" } => TestRole.Hook,
        _ => TestRole.Helper,
    };

    internal static bool IsTest(MethodDeclarationSyntax method) => Attributes(method).Any(IsTestAttribute);

    /// <summary>Whether a method asserts or skips without the help of another one.</summary>
    internal static bool ChecksItself(MethodDeclarationSyntax method) => Calls(method).Any(static call => IsSkip(call) || Asserts(call));

    internal static IEnumerable<InvocationExpressionSyntax> Calls(BaseMethodDeclarationSyntax method) => method.DescendantNodes().OfType<InvocationExpressionSyntax>();

    private static IEnumerable<InvocationExpressionSyntax> Assertions(BaseMethodDeclarationSyntax method, TestHelpers helpers) =>
        Calls(method).Where(call => IsOutermost(call) && !IsSkip(call)
            && (Asserts(call) || ChainOf(call).OfType<InvocationExpressionSyntax>().Any(inner => helpers.Resolve(inner, TestHelpers.TypeOf(method)).Any())));

    private static bool Asserts(InvocationExpressionSyntax call) =>
        !IsSkip(call) && ChainOf(call).Select(TestHelpers.LastNameOf).OfType<string>()
            .Any(static name => name.StartsWith("Assert", StringComparison.Ordinal) || name is "Verify" or "VerifyAll" or "VerifyNoOtherCalls");

    /// <summary><c>Assert.Skip</c>, <c>Assert.SkipWhen</c>, <c>Assert.SkipUnless</c> or <c>SkipException.ForSkip</c>.</summary>
    private static bool IsSkip(InvocationExpressionSyntax call) =>
        call.Expression is MemberAccessExpressionSyntax member && (TestHelpers.LastNameOf(member.Expression), member.Name.Identifier.ValueText) switch
        {
            ("Assert", var name) => name.StartsWith(Skip, StringComparison.Ordinal),
            ("SkipException", _) => true,
            _ => false,
        };

    /// <summary><c>SkipWhen</c> and <c>SkipUnless</c> bring their condition with them.</summary>
    private static bool IsUnconditional(InvocationExpressionSyntax skip, BaseMethodDeclarationSyntax method) =>
        (TestHelpers.LastNameOf(skip.Expression) is Skip or "ForSkip") && !Conditions(skip, method).Any();

    /// <summary>
    /// A <c>return</c> without a value before an assertion ends a test like a skip, and the test even counts as passed. In a
    /// hook it ends only the hook.
    /// </summary>
    private static IEnumerable<ReturnStatementSyntax> EarlyReturns(BaseMethodDeclarationSyntax method) =>
        method.DescendantNodes(static node => node is not (AnonymousFunctionExpressionSyntax or LocalFunctionStatementSyntax)).OfType<ReturnStatementSyntax>()
            .Where(static statement => statement.Expression is null);

    private static bool IsTestAttribute(AttributeSyntax attribute) => NameOf(attribute) is "Fact" or "Theory";

    /// <summary>An attribute that brings the data of a test.</summary>
    private static bool IsRow(AttributeSyntax attribute) => NameOf(attribute) is "InlineData" or "MemberData" or "ClassData";

    private static bool HasCondition(AttributeSyntax attribute) => Sets(attribute, "SkipWhen") || Sets(attribute, "SkipUnless");

    /// <summary><c>SkipExceptions</c> turns a failed assertion into a skip.</summary>
    private static bool CanSkip(AttributeSyntax attribute) => HasCondition(attribute) || Sets(attribute, "SkipExceptions");

    private static bool IsSwitchedOff(AttributeSyntax attribute) => Sets(attribute, "Explicit") || (Sets(attribute, Skip) && !HasCondition(attribute));

    private static bool Sets(AttributeSyntax attribute, string property) =>
        attribute.ArgumentList?.Arguments.Any(argument => string.Equals(argument.NameEquals?.Name.Identifier.ValueText, property, StringComparison.Ordinal)) == true;

    /// <summary>The code without comments and layout. A line break inside a token is LF, so that every checkout gives the same text.</summary>
    private static string TextOf(SyntaxNode node) =>
        string.Join(' ', node.DescendantTokens().Select(static token => token.Text.Replace("\r\n", "\n", StringComparison.Ordinal)));

    private static bool IsOutermost(InvocationExpressionSyntax call)
    {
        SyntaxNode node = call;
        while (node.Parent is MemberAccessExpressionSyntax)
        {
            node = node.Parent;
        }

        return node == call || node.Parent is not InvocationExpressionSyntax;
    }

    /// <summary>The parts of a call chain, the last one first.</summary>
    private static IEnumerable<ExpressionSyntax> ChainOf(InvocationExpressionSyntax call)
    {
        for (ExpressionSyntax? node = call; node is not null;)
        {
            yield return node;
            node = node switch
            {
                InvocationExpressionSyntax inner => inner.Expression,
                MemberAccessExpressionSyntax member => member.Expression,
                _ => null,
            };
        }
    }

    private static string WithConditions(SyntaxNode node, BaseMethodDeclarationSyntax method) => string.Concat(Conditions(node, method).Reverse()) + TextOf(node);

    /// <summary>The conditions around a node, the innermost first. An assertion that moves under one checks less.</summary>
    private static IEnumerable<string> Conditions(SyntaxNode node, BaseMethodDeclarationSyntax method)
    {
        for (var child = node; child != method && child.Parent is { } parent; child = parent)
        {
            if (parent is IfStatementSyntax branch && child == branch.Statement)
            {
                yield return $"if ({TextOf(branch.Condition)}) ";
            }
            else if (parent is ElseClauseSyntax { Parent: IfStatementSyntax other })
            {
                yield return $"else ({TextOf(other.Condition)}) ";
            }
        }
    }

    private static IEnumerable<AttributeSyntax> Attributes(MemberDeclarationSyntax member) => member.AttributeLists.SelectMany(static list => list.Attributes);

    /// <summary>The simple name of an attribute, however the source spells it.</summary>
    private static string NameOf(AttributeSyntax attribute)
    {
        var name = TestHelpers.LastNameOf(attribute.Name) ?? string.Empty;
        return name.EndsWith("Attribute", StringComparison.Ordinal) ? name[..^"Attribute".Length] : name;
    }
}
