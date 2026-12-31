namespace LocalStack.Client.Generators;

/// <summary>What the generated code does when it is asked for a new configuration of a client.</summary>
internal enum ConfigCreation
{
    Direct,
    ThrowsNoMatch,
    ThrowsSeveralMatches,
    ThrowsNoConstructor,
}
