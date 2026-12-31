using System;
using System.Collections.Immutable;
using System.Linq;

namespace LocalStack.Client.Generators;

/// <summary>The client and configuration types of one referenced assembly, by metadata name.</summary>
internal sealed class ReferenceModel(string assemblyIdentity, ImmutableArray<string> identities) : IEquatable<ReferenceModel>
{
    public string AssemblyIdentity { get; } = assemblyIdentity;
    public ImmutableArray<string> Identities { get; } = identities;
    public bool Equals(ReferenceModel? other) => other != null && string.Equals(AssemblyIdentity, other.AssemblyIdentity, StringComparison.Ordinal) &&
        Identities.SequenceEqual(other.Identities, StringComparer.Ordinal);
    public override bool Equals(object? obj) => obj is ReferenceModel other && Equals(other);
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(AssemblyIdentity);
}
