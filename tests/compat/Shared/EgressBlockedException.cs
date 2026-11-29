using System;

namespace LocalStack.Client.Compat.Harness;

/// <summary>Thrown by the egress guard behind the capture handler: a request reached it, so the capture did not stop it.</summary>
/// <remarks>The parameterless and inner-exception constructors exist only because CA1032 requires them.</remarks>
internal sealed class EgressBlockedException : InvalidOperationException
{
    public EgressBlockedException()
    {
    }

    public EgressBlockedException(string message) : base(message)
    {
    }

    public EgressBlockedException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
