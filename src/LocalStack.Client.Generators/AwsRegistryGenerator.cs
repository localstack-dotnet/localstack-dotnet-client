using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace LocalStack.Client.Generators;

/// <summary>Writes a registry of direct operations for the AWS clients that a project declares or references.</summary>
[Generator(LanguageNames.CSharp)]
public sealed class AwsRegistryGenerator : IIncrementalGenerator
{
    private static readonly ConditionalWeakTable<MetadataReference, Dictionary<string, ReferenceModel>> References = new();

    /// <inheritdoc />
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        IncrementalValuesProvider<string> declarations = context.SyntaxProvider.CreateSyntaxProvider(
            static (node, _) => node is ClassDeclarationSyntax { BaseList: not null },
            static (syntax, token) => syntax.SemanticModel.GetDeclaredSymbol((ClassDeclarationSyntax)syntax.Node, token) is INamedTypeSymbol type
                ? SymbolRules.MetadataName(type) : "");
        // String equality prevents unchanged plans from invalidating emission.
        // Symbols remain inside the classification transform.
        var referenceContext = context.CompilationProvider.Select(static (compilation, token) => ReferencedClients.Prepare(References, compilation, token))
            .WithTrackingName("ReferenceContext");
        var references = context.MetadataReferencesProvider.Combine(referenceContext)
            .SelectMany(static (input, _) => ReferencedClients.Find(References, input.Left, input.Right))
            .WithTrackingName("ReferenceDiscovery");
        IncrementalValueProvider<string> source = declarations.Collect().Combine(references.Collect()).Combine(context.CompilationProvider)
            .Select(static (input, token) => RegistryPlanner.Create(input.Right, input.Left.Left, input.Left.Right, token) is { } plan ? RegistryEmitter.Emit(plan) : "")
            .WithComparer(StringComparer.Ordinal).WithTrackingName("RegistryPlan");
        context.RegisterSourceOutput(source, static (output, text) =>
        {
            if (text.Length != 0)
            {
                output.AddSource("LocalStackGeneratedRegistry.g.cs", SourceText.From(text, Encoding.UTF8));
            }
        });
    }
}
