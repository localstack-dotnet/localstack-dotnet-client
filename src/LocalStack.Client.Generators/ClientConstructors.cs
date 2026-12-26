using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;
using static LocalStack.Client.Generators.SymbolRules;

namespace LocalStack.Client.Generators;

/// <summary>Finds the constructors of a client that take credentials and a configuration.</summary>
internal sealed class ClientConstructors(Compilation compilation, INamedTypeSymbol credentials, INamedTypeSymbol configBase)
{
    /// <summary>Returns null when generated code could choose another constructor than reflection does. The most derived configuration is first.</summary>
    internal ImmutableArray<IMethodSymbol>? Find(INamedTypeSymbol client)
    {
        IMethodSymbol[] constructors = client.InstanceConstructors.Where(constructor => constructor.DeclaredAccessibility == Accessibility.Public).ToArray();

        // The compiler could bind the generated call to one of these.
        if (constructors.Any(constructor => HasParams(constructor) || HasOptionalTail(constructor) || AlsoTakesTheArguments(constructor)))
        {
            return null;
        }

        IMethodSymbol[] candidates = constructors.Where(TakesCredentialsAndConfiguration).ToArray();
        bool areCallable = candidates.All(constructor => IsCallable(client, constructor));
        bool areOrdered = candidates.All(first => candidates.All(second => AreRelated(ConfigOf(first), ConfigOf(second))));

        return areCallable && areOrdered
            ? candidates.OrderByDescending(constructor => Hierarchy(ConfigOf(constructor), configBase).Count()).ToImmutableArray()
            : null;
    }

    internal static INamedTypeSymbol ConfigOf(IMethodSymbol constructor) => (INamedTypeSymbol)constructor.Parameters[1].Type;

    private static bool HasParams(IMethodSymbol constructor) => constructor.Parameters.Any(parameter => parameter.IsParams);

    private static bool HasOptionalTail(IMethodSymbol constructor) =>
        constructor.Parameters.Length > 2 && constructor.Parameters.Skip(2).All(parameter => parameter.IsOptional);

    private bool AlsoTakesTheArguments(IMethodSymbol constructor) =>
        constructor.Parameters.Length == 2 && (AlsoTakesCredentials(constructor.Parameters[0].Type) || AlsoTakesAConfiguration(constructor.Parameters[1].Type));

    private bool AlsoTakesCredentials(ITypeSymbol type) =>
        !Same(type, credentials) &&
        (compilation.ClassifyCommonConversion(credentials, type).IsImplicit || (type is INamedTypeSymbol named && DerivesFrom(named, credentials)));

    private bool AlsoTakesAConfiguration(ITypeSymbol type) =>
        type is INamedTypeSymbol named && !DerivesFrom(named, configBase) &&
        (named.TypeKind == TypeKind.Interface || compilation.ClassifyCommonConversion(configBase, named).IsImplicit);

    private bool TakesCredentialsAndConfiguration(IMethodSymbol constructor) =>
        constructor.Parameters.Length == 2 && Same(constructor.Parameters[0].Type, credentials) &&
        constructor.Parameters[1].Type is INamedTypeSymbol config && DerivesFrom(config, configBase);

    private bool IsCallable(INamedTypeSymbol client, IMethodSymbol constructor) =>
        constructor.Parameters.All(parameter => parameter.RefKind == RefKind.None) && CanConstruct(client, constructor) &&
        CanUseConfig(compilation, ConfigOf(constructor));

    private static bool AreRelated(INamedTypeSymbol first, INamedTypeSymbol second) => DerivesFrom(first, second) || DerivesFrom(second, first);
}
