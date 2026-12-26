using System.Collections.Immutable;
using Microsoft.CodeAnalysis;

namespace LocalStack.Client.Generators;

/// <summary>A client that gets generated operations.</summary>
/// <param name="Type">The client.</param>
/// <param name="Metadata">The type of its private <c>serviceMetadata</c> field, or null when it has none.</param>
/// <param name="Constructors">Its constructors with credentials and a configuration, the most derived configuration first.</param>
/// <param name="Creation">How the code creates its configuration.</param>
/// <param name="Config">The configuration that reflection would choose, or null when it finds none or several.</param>
internal sealed record ClientPlan(INamedTypeSymbol Type, ITypeSymbol? Metadata, ImmutableArray<IMethodSymbol> Constructors, ConfigCreation Creation, INamedTypeSymbol? Config);
