using System.Collections.Immutable;

namespace LocalStack.Client.Generators;

/// <summary>Everything that the registry of one compilation contains, in the order in which it is written.</summary>
internal sealed record RegistryPlan(ImmutableArray<ClientPlan> Clients, ImmutableArray<ConfigPlan> Configs);
