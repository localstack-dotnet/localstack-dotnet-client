using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using Microsoft.CodeAnalysis;

namespace LocalStack.Client.Generators;

/// <summary>Finds the clients and configurations of referenced assemblies, once for each reference and AWS SDK core.</summary>
internal static class ReferencedClients
{
    internal static ReferenceContext Prepare(ConditionalWeakTable<MetadataReference, Dictionary<string, ReferenceModel>> cache, Compilation compilation,
        CancellationToken token)
    {
        INamedTypeSymbol? clientBase = compilation.GetTypeByMetadataName("Amazon.Runtime.AmazonServiceClient");
        INamedTypeSymbol? configBase = compilation.GetTypeByMetadataName("Amazon.Runtime.ClientConfig");

        if (clientBase == null || configBase == null)
        {
            return new ReferenceContext("", "");
        }

        IAssemblySymbol[] assemblies = compilation.References.Select(compilation.GetAssemblyOrModuleSymbol).OfType<IAssemblySymbol>().ToArray();
        var eligible = new HashSet<string>(StringComparer.Ordinal) { clientBase.ContainingAssembly.Name };
        bool changed;
        do
        {
            changed = false;
            foreach (IAssemblySymbol assembly in assemblies.Where(assembly =>
                assembly.Modules.Any(module => module.ReferencedAssemblies.Any(dependency => eligible.Contains(dependency.Name)))))
            {
                changed |= eligible.Add(assembly.Name);
            }
        }
        while (changed);

        string coreIdentity = clientBase.ContainingAssembly.Identity.GetDisplayName();
        var identities = new StringBuilder("\n");
        foreach (MetadataReference reference in compilation.References)
        {
            if (compilation.GetAssemblyOrModuleSymbol(reference) is not IAssemblySymbol assembly || !eligible.Contains(assembly.Name))
            {
                continue;
            }

            Dictionary<string, ReferenceModel> models = cache.GetValue(reference, _ => new Dictionary<string, ReferenceModel>(StringComparer.Ordinal));
            lock (models)
            {
                if (!models.ContainsKey(coreIdentity))
                {
                    ReferenceModel model = Discover(assembly, clientBase, configBase, token);
                    models.Add(coreIdentity, model);
                }
            }

            identities.Append(assembly.Identity.GetDisplayName()).Append('\n');
        }

        return new ReferenceContext(coreIdentity, identities.ToString());
    }

    internal static ImmutableArray<ReferenceModel> Find(ConditionalWeakTable<MetadataReference, Dictionary<string, ReferenceModel>> cache,
        MetadataReference reference, ReferenceContext context)
    {
        if (cache.TryGetValue(reference, out Dictionary<string, ReferenceModel>? models))
        {
            lock (models)
            {
                if (models.TryGetValue(context.CoreIdentity, out ReferenceModel? model) &&
                    context.Assemblies.IndexOf("\n" + model.AssemblyIdentity + "\n", StringComparison.Ordinal) >= 0)
                {
                    return ImmutableArray.Create(model);
                }
            }
        }

        return ImmutableArray<ReferenceModel>.Empty;
    }

    private static ReferenceModel Discover(IAssemblySymbol assembly, INamedTypeSymbol clientBase, INamedTypeSymbol configBase, CancellationToken token)
    {
        var names = new List<string>();
        void VisitType(INamedTypeSymbol type)
        {
            token.ThrowIfCancellationRequested();

            if (type.DeclaredAccessibility != Accessibility.Public)
            {
                return;
            }

            if (SymbolRules.DerivesFrom(type, clientBase) || SymbolRules.DerivesFrom(type, configBase))
            {
                names.Add(SymbolRules.MetadataName(type));
            }
            foreach (INamedTypeSymbol nested in type.GetTypeMembers())
            {
                VisitType(nested);
            }
        }

        void VisitNamespace(INamespaceSymbol space)
        {
            foreach (INamespaceSymbol child in space.GetNamespaceMembers())
            {
                VisitNamespace(child);
            }

            foreach (INamedTypeSymbol type in space.GetTypeMembers())
            {
                VisitType(type);
            }
        }

        VisitNamespace(assembly.GlobalNamespace);
        return new ReferenceModel(assembly.Identity.GetDisplayName(), names.ToImmutableArray());
    }
}
