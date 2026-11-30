using System;

namespace LocalStack.Client.Functional.Tests.Fixtures;

/// <summary>Thrown by <see cref="EmulatorEgressGuard" /> for an SDK request that would leave the test emulators.</summary>
// Qualified: this file is also compiled into the functional tests, whose global using of Amazon.CloudFormation.Model brings a
// second InvalidOperationException; the probes that link it would compile either way.
internal sealed class EgressBlockedException : System.InvalidOperationException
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
