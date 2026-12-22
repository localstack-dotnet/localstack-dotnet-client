// An alias, because this file is also compiled into the functional tests, whose global using of Amazon.CloudFormation.Model
// brings a second InvalidOperationException. The probes that link the file do not have it.
using InvalidOperationException = System.InvalidOperationException;

namespace LocalStack.Client.Functional.Tests.Fixtures;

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
