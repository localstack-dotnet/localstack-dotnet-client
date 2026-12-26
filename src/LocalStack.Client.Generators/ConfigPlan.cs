using Microsoft.CodeAnalysis;

namespace LocalStack.Client.Generators;

/// <summary>A configuration that gets generated operations. Its region is plain when <c>RegionEndpoint</c> is the one of the SDK's base class.</summary>
internal sealed record ConfigPlan(INamedTypeSymbol Type, PathStyle PathStyle, bool HasPlainRegion);
