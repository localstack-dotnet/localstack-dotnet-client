using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace LocalStack.Build.RepositoryChecks;

/// <summary>
/// The methods under <c>tests/</c> that assert or skip for a test, found by the way a call names them.
/// </summary>
internal sealed class TestHelpers
{
    private readonly TestTypes _types;
    private readonly ILookup<string, MethodDeclarationSyntax> _byName;
    private readonly HashSet<MethodDeclarationSyntax> _checking;

    internal TestHelpers(IEnumerable<MethodDeclarationSyntax> methods, TestTypes types)
    {
        _types = types;
        var candidates = methods.Where(static method => !TestMemberReader.IsTest(method)).ToArray();
        _byName = candidates.ToLookup(static method => method.Identifier.ValueText, StringComparer.Ordinal);
        _checking = [.. candidates.Where(TestMemberReader.ChecksItself)];
    }

    /// <summary>The full names of the helpers that a call can reach.</summary>
    internal IEnumerable<string> Resolve(InvocationExpressionSyntax call, string callerType) => Reach(call, callerType).Where(_checking.Contains).Select(NameOf);

    /// <summary>
    /// The methods that a call can reach: through its class, through an object, or, without either, in the caller's class and
    /// what it derives from.
    /// </summary>
    private IEnumerable<MethodDeclarationSyntax> Reach(InvocationExpressionSyntax call, string callerType)
    {
        if (call.Expression is SimpleNameSyntax simple)
        {
            var named = _byName[simple.Identifier.ValueText].Where(method => IsVisibleFrom(call, method)).ToArray();
            return _types.Lineage(callerType).Select(type => named.Where(method => string.Equals(TypeOf(method), type, StringComparison.Ordinal)).ToArray())
                .FirstOrDefault(static found => found.Length > 0) ?? [];
        }

        if (call.Expression is not MemberAccessExpressionSyntax member)
        {
            return [];
        }

        var candidates = _byName[member.Name.Identifier.ValueText].Where(method => IsVisibleFrom(call, method)).ToArray();
        var receiver = LastNameOf(member.Expression);
        var ofClass = candidates.Where(method => string.Equals(TypeOf(method), receiver, StringComparison.Ordinal)).ToArray();
        return ofClass.Length > 0 ? ofClass : candidates.Where(IsInstanceCall);
    }

    internal static string TypeOf(BaseMethodDeclarationSyntax method) => ((TypeDeclarationSyntax)method.Parent!).Identifier.ValueText;

    internal static string NameOf(BaseMethodDeclarationSyntax method) =>
        $"{TypeOf(method)}.{(method is MethodDeclarationSyntax { Identifier: var name } ? name.ValueText : "constructor")}";

    /// <summary>The last name of a plain name or path, as <c>Assert</c> in <c>Xunit.Assert</c>. A call has none.</summary>
    internal static string? LastNameOf(ExpressionSyntax expression) => expression switch
    {
        SimpleNameSyntax simple => simple.Identifier.ValueText,
        QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
        MemberAccessExpressionSyntax member => member.Name.Identifier.ValueText,
        _ => null,
    };

    /// <summary>
    /// Whether the call stands inside every type that keeps the method, or a type around it, private. A nested type and a
    /// member without a modifier are private.
    /// </summary>
    private static bool IsVisibleFrom(SyntaxNode call, MethodDeclarationSyntax method) =>
        method.AncestorsAndSelf().OfType<MemberDeclarationSyntax>()
            .Where(static member => member.Parent is TypeDeclarationSyntax and not InterfaceDeclarationSyntax && IsPrivate(member))
            .All(member => call.Ancestors().OfType<TypeDeclarationSyntax>().Contains((TypeDeclarationSyntax)member.Parent!));

    private static bool IsPrivate(MemberDeclarationSyntax member) =>
        !member.Modifiers.Any(static modifier => modifier.Kind() is SyntaxKind.PublicKeyword or SyntaxKind.InternalKeyword or SyntaxKind.ProtectedKeyword)
            && (member as MethodDeclarationSyntax)?.ExplicitInterfaceSpecifier is null;

    private static bool IsInstanceCall(MethodDeclarationSyntax method) =>
        !method.Modifiers.Any(SyntaxKind.StaticKeyword) || method.ParameterList.Parameters.Take(1).Any(static parameter => parameter.Modifiers.Any(SyntaxKind.ThisKeyword));
}
