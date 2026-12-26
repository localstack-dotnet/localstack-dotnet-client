using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using Microsoft.CodeAnalysis;
using static LocalStack.Client.Generators.SymbolRules;

namespace LocalStack.Client.Generators;

/// <summary>Decides which clients and configurations of a compilation get generated operations, and which ones.</summary>
internal sealed class RegistryPlanner(Compilation compilation, INamedTypeSymbol clientBase, INamedTypeSymbol configBase, INamedTypeSymbol credentials)
{
    private readonly HashSet<INamedTypeSymbol> _clients = new(SymbolEqualityComparer.Default);
    private readonly HashSet<INamedTypeSymbol> _configs = new(SymbolEqualityComparer.Default);
    private readonly ClientConstructors _constructors = new(compilation, credentials, configBase);

    /// <summary>Returns null for a compilation that the generated code does not work in.</summary>
    internal static RegistryPlan? Create(Compilation compilation, IEnumerable<string> declarations, IEnumerable<ReferenceModel> references, CancellationToken token)
    {
        // Private SDK fields are omitted by the consumer's default metadata import policy.
        // Rebind symbols with full metadata; the emitted code still uses exact accessors.
        compilation = compilation.WithOptions(compilation.Options.WithMetadataImportOptions(MetadataImportOptions.All));
        INamedTypeSymbol? clientBase = compilation.GetTypeByMetadataName("Amazon.Runtime.AmazonServiceClient");
        INamedTypeSymbol? configBase = compilation.GetTypeByMetadataName("Amazon.Runtime.ClientConfig");
        INamedTypeSymbol? credentials = compilation.GetTypeByMetadataName("Amazon.Runtime.AWSCredentials");

        if (clientBase == null || configBase == null || credentials == null ||
            compilation.GetTypeByMetadataName("LocalStack.Client.Session") == null ||
            compilation.GetTypeByMetadataName("System.Runtime.CompilerServices.UnsafeAccessorTypeAttribute") == null ||
            compilation.GetSpecialType(SpecialType.System_Object).ContainingAssembly.Identity.Version.Major < 10)
        {
            return null;
        }

        var planner = new RegistryPlanner(compilation, clientBase, configBase, credentials);
        planner.AddTypes(compilation.Assembly, declarations.Distinct(StringComparer.Ordinal), own: true, token);
        Dictionary<string, IAssemblySymbol> assemblies = compilation.References.Select(compilation.GetAssemblyOrModuleSymbol).OfType<IAssemblySymbol>()
            .GroupBy(assembly => assembly.Identity.GetDisplayName(), StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        foreach (ReferenceModel reference in references)
        {
            if (assemblies.TryGetValue(reference.AssemblyIdentity, out IAssemblySymbol? assembly))
            {
                planner.AddTypes(assembly, reference.Identities, own: false, token);
            }
        }

        return planner.Plan();
    }

    /// <summary>Adds the clients among the types, and from the project itself also its configurations.</summary>
    private void AddTypes(IAssemblySymbol assembly, IEnumerable<string> names, bool own, CancellationToken token)
    {
        foreach (INamedTypeSymbol type in names.Select(assembly.GetTypeByMetadataName).OfType<INamedTypeSymbol>())
        {
            token.ThrowIfCancellationRequested();

            if (DerivesFrom(type, clientBase) && !type.IsAbstract && CanName(compilation, type))
            {
                _clients.Add(type);
            }
            else if (own && DerivesFrom(type, configBase) && !Same(type, configBase) && CanUseConfig(compilation, type))
            {
                _configs.Add(type);
            }
        }
    }

    private RegistryPlan Plan()
    {
        ImmutableArray<ClientPlan> clients = _clients.OrderBy(Identity, StringComparer.Ordinal).Select(PlanClient).OfType<ClientPlan>().ToImmutableArray();
        _configs.UnionWith(clients.Select(client => client.Config).OfType<INamedTypeSymbol>());

        return new RegistryPlan(clients, _configs.OrderBy(Identity, StringComparer.Ordinal).Select(PlanConfig).ToImmutableArray());
    }

    /// <summary>Returns null for a client that stays with the reflection fallback.</summary>
    private ClientPlan? PlanClient(INamedTypeSymbol client)
    {
        ITypeSymbol? metadata = client.GetMembers("serviceMetadata").OfType<IFieldSymbol>()
            .FirstOrDefault(member => member.IsStatic && member.DeclaredAccessibility != Accessibility.Public)?.Type;
        bool canReadMetadata = metadata == null || (compilation.IsSymbolAccessibleWithin(metadata, compilation.Assembly) && !HasDiagnosticAttribute(metadata));

        if (!canReadMetadata || _constructors.Find(client) is not { } constructors)
        {
            return null;
        }

        // Reflection chooses the constructor by the names of its parameters.
        INamedTypeSymbol[] matches = constructors.Where(constructor => string.Equals(constructor.Parameters[0].Name, "credentials", StringComparison.Ordinal) &&
            string.Equals(constructor.Parameters[1].Name, "clientConfig", StringComparison.Ordinal))
            .Select(ClientConstructors.ConfigOf).Where(config => !Same(config, configBase)).ToArray();
        ConfigCreation creation = matches.Length switch
        {
            0 => ConfigCreation.ThrowsNoMatch,
            1 => HasPlainConstructor(matches[0]) ? ConfigCreation.Direct : ConfigCreation.ThrowsNoConstructor,
            _ => ConfigCreation.ThrowsSeveralMatches,
        };

        return new ClientPlan(client, metadata, constructors, creation, matches.Length == 1 ? matches[0] : null);
    }

    private static bool HasPlainConstructor(INamedTypeSymbol config) =>
        !config.IsAbstract && config.InstanceConstructors.Any(ctor => ctor.DeclaredAccessibility == Accessibility.Public && ctor.Parameters.Length == 0);

    private ConfigPlan PlanConfig(INamedTypeSymbol config)
    {
        INamedTypeSymbol[] types = Hierarchy(config, configBase).ToArray();
        // An indexer can have the name in metadata only.
        ISymbol[] members = types.SelectMany(type => type.GetMembers("ForcePathStyle").Concat(
            type.GetMembers("this[]").Where(member => string.Equals(member.MetadataName, "ForcePathStyle", StringComparison.Ordinal)))).ToArray();
        PathStyle pathStyle = members.Length switch
        {
            0 => PathStyle.None,
            1 when IsSettableFlag(members[0]) => PathStyle.Settable,
            _ => PathStyle.Unusual,
        };

        return new ConfigPlan(config, pathStyle, types.All(type => type.GetMembers("RegionEndpoint").Length == 0));
    }

    private bool IsSettableFlag(ISymbol member) =>
        member is IPropertySymbol { IsStatic: false, IsIndexer: false, Type.SpecialType: SpecialType.System_Boolean } property &&
        property.GetMethod?.DeclaredAccessibility == Accessibility.Public &&
        property.SetMethod is { DeclaredAccessibility: Accessibility.Public, IsInitOnly: false } &&
        !HasDiagnosticAttribute(property) && compilation.IsSymbolAccessibleWithin(property.ContainingType, compilation.Assembly);
}
