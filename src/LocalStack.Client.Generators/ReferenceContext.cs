namespace LocalStack.Client.Generators;

/// <summary>Which referenced assemblies can hold clients, as text, so that the generator compares it by value.</summary>
internal sealed record ReferenceContext(string CoreIdentity, string Assemblies);
