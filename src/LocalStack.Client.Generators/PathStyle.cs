namespace LocalStack.Client.Generators;

/// <summary>Whether a configuration has a <c>ForcePathStyle</c> that generated code can set. An unusual one stays with the reflection fallback.</summary>
internal enum PathStyle
{
    None,
    Settable,
    Unusual,
}
