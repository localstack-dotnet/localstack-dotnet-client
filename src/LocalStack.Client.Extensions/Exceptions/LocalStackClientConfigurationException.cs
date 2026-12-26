namespace LocalStack.Client.Extensions.Exceptions;

/// <summary>A registered client cannot be created, because its registration or the registered session does not support it.</summary>
[Serializable]
public class LocalStackClientConfigurationException : Exception
{
    /// <summary>
    /// Construct instance of ConfigurationException
    /// </summary>
    /// <param name="message">The error message.</param>
    public LocalStackClientConfigurationException(string message) : base(message)
    {
    }

    /// <summary>
    /// Construct instance of ConfigurationException
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="exception">Original exception.</param>
    public LocalStackClientConfigurationException(string message, Exception exception) : base(message, exception)
    {
    }

    /// <inheritdoc />
    public LocalStackClientConfigurationException()
    {
    }

    /// <summary>
    /// Serialization constructor.
    /// </summary>
    /// <param name="serializationInfo">The information to use when serializing the exception.</param>
    /// <param name="streamingContext">The context for the serialization.</param>
#if NET8_0_OR_GREATER
    [Obsolete("This API supports obsolete formatter-based serialization. It should not be called or extended by application code.", DiagnosticId = "SYSLIB0051")]
#endif
    protected LocalStackClientConfigurationException(SerializationInfo serializationInfo, StreamingContext streamingContext) : base(serializationInfo, streamingContext)
    {
    }
}
