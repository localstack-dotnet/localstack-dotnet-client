using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace LocalStack.Client.Generators;

/// <summary>What generated code of a consumer may name and construct.</summary>
internal static class SymbolRules
{
    internal static bool CanUseConfig(Compilation compilation, INamedTypeSymbol config)
    {
        var constructor = config.InstanceConstructors.FirstOrDefault(ctor => ctor.DeclaredAccessibility == Accessibility.Public && ctor.Parameters.Length == 0);
        return CanName(compilation, config) && (constructor == null || CanConstruct(config, constructor));
    }

    internal static bool CanConstruct(INamedTypeSymbol type, IMethodSymbol constructor) => !HasDiagnosticAttribute(constructor) &&
        (!Hierarchy(type, null).Any(current =>
            current.GetMembers().Any(member => member is IPropertySymbol { IsRequired: true } or IFieldSymbol { IsRequired: true })) ||
         constructor.GetAttributes().Any(attribute => string.Equals(attribute.AttributeClass?.ToDisplayString(),
             "System.Diagnostics.CodeAnalysis.SetsRequiredMembersAttribute", StringComparison.Ordinal)));

    internal static bool CanName(Compilation compilation, INamedTypeSymbol type)
    {
        if (HasDiagnosticAttribute(type))
        {
            return false;
        }

        for (var current = type; current != null; current = current.ContainingType)
        {
            if (current.IsGenericType || current.IsFileLocal || current.DeclaredAccessibility is not (Accessibility.Public or Accessibility.Internal))
            {
                return false;
            }
        }

        var reference = compilation.GetMetadataReference(type.ContainingAssembly);
        return compilation.IsSymbolAccessibleWithin(type, compilation.Assembly) &&
            (Same(type.ContainingAssembly, compilation.Assembly) || (reference != null &&
                (reference.Properties.Aliases.IsDefaultOrEmpty || reference.Properties.Aliases.Contains("global", StringComparer.Ordinal)))) &&
            HasUniqueName(compilation, type);
    }

    internal static bool HasDiagnosticAttribute(ISymbol symbol)
    {
        for (var current = symbol; current != null; current = current.ContainingType)
        {
            if (current.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() is
                "System.ObsoleteAttribute" or "System.Diagnostics.CodeAnalysis.ExperimentalAttribute"))
            {
                return true;
            }
        }

        return false;
    }

    internal static IEnumerable<INamedTypeSymbol> Hierarchy(INamedTypeSymbol type, INamedTypeSymbol? stop)
    {
        for (var current = type; current != null && !Same(current, stop); current = current.BaseType)
        {
            yield return current;
        }
    }

    internal static bool DerivesFrom(INamedTypeSymbol type, INamedTypeSymbol baseType) =>
        Same(type, baseType) || (Hierarchy(type, baseType).LastOrDefault()?.BaseType is INamedTypeSymbol last && Same(last, baseType));

    internal static bool Same(ISymbol? first, ISymbol? second) => SymbolEqualityComparer.Default.Equals(first, second);

    internal static string Name(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    internal static string Identity(INamedTypeSymbol type) => type.ContainingAssembly.Identity.GetDisplayName() + ":" + MetadataName(type);

    internal static string MetadataName(INamedTypeSymbol type)
    {
        var prefix = type.ContainingNamespace.IsGlobalNamespace ? "" : type.ContainingNamespace.ToDisplayString() + ".";
        return type.ContainingType != null ? MetadataName(type.ContainingType) + "+" + type.MetadataName : prefix + type.MetadataName;
    }

    private static bool HasUniqueName(Compilation compilation, INamedTypeSymbol type)
    {
        if (type.ContainingType != null)
        {
            return HasUniqueName(compilation, type.ContainingType);
        }

        var names = new Stack<string>();
        for (var space = type.ContainingNamespace; !space.IsGlobalNamespace; space = space.ContainingNamespace)
        {
            names.Push(space.Name);
        }

        var current = compilation.GlobalNamespace;
        while (names.Count != 0)
        {
            var members = current.GetMembers(names.Pop()).ToArray();

            if (members.Length != 1 || members[0] is not INamespaceSymbol next)
            {
                return false;
            }

            current = next;
        }

        var types = current.GetTypeMembers(type.Name, type.Arity);
        return types.Length == 1 && Same(types[0], type);
    }
}
