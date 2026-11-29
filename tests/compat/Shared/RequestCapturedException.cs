using System;
using System.Collections.Generic;

namespace LocalStack.Client.Compat.Harness;

/// <summary>Carries a captured request's observations out of the SDK pipeline; nothing was sent.</summary>
internal sealed class RequestCapturedException : InvalidOperationException
{
    public RequestCapturedException()
    {
        Observations = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    public RequestCapturedException(string message) : base(message)
    {
        Observations = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    public RequestCapturedException(string message, Exception innerException) : base(message, innerException)
    {
        Observations = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    internal RequestCapturedException(Dictionary<string, string> observations) : base("The request was captured before it was sent.")
    {
        Observations = observations;
    }

    public IReadOnlyDictionary<string, string> Observations { get; }
}
