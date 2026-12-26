namespace LocalStack.Client.Exceptions;

/// <summary>A client cannot be created with these options, or a callback changed where the client sends its requests.</summary>
[Serializable]
public class MisconfiguredClientException : LocalStackClientException
{
    /// <inheritdoc />
    public MisconfiguredClientException(string message) : base(message)
    {
    }

    /// <inheritdoc />
    public MisconfiguredClientException(string message, Exception exception) : base(message, exception)
    {
    }

    /// <inheritdoc />
    public MisconfiguredClientException()
    {
    }

    /// <inheritdoc />
#if NET8_0_OR_GREATER
    [Obsolete("This API supports obsolete formatter-based serialization. It should not be called or extended by application code.", DiagnosticId = "SYSLIB0051")]
#endif
    protected MisconfiguredClientException(SerializationInfo serializationInfo, StreamingContext streamingContext) : base(serializationInfo, streamingContext)
    {
    }
}
