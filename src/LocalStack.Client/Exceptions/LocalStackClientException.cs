#if NETFRAMEWORK
using System.Runtime.InteropServices;
#endif

namespace LocalStack.Client.Exceptions;

/// <summary>The base of <see cref="MisconfiguredClientException" />.</summary>
[Serializable]
#if NETFRAMEWORK
public class LocalStackClientException : Exception, _Exception
#else
public class LocalStackClientException : Exception
#endif
{
    /// <summary>
    /// Construct instance of ConfigurationException
    /// </summary>
    /// <param name="message">The error message.</param>
    protected LocalStackClientException(string message) : base(message)
    {
    }

    /// <summary>
    /// Construct instance of ConfigurationException
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="exception">Original exception.</param>
    protected LocalStackClientException(string message, Exception exception) : base(message, exception)
    {
    }

    /// <inheritdoc />
    protected LocalStackClientException()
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
    protected LocalStackClientException(SerializationInfo serializationInfo, StreamingContext streamingContext) : base(serializationInfo, streamingContext)
    {
    }
}
