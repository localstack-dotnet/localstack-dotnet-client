using System;

namespace LocalStack.Tests.Common;

/// <summary>Thrown by <see cref="EmulatorEgressGuard" /> for an SDK request that would leave the test emulators.</summary>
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
