using System;
using System.Collections.Generic;

namespace LocalStack.Client.Compat.Harness;

/// <summary>The SigV4 credential scope of a signed request or presigned URL, without the date, secret or signature.</summary>
internal sealed class SigningScope
{
    private SigningScope(string accessKeyId, string region, string service)
    {
        AccessKeyId = accessKeyId;
        Region = region;
        Service = service;
    }

    public string AccessKeyId { get; }

    public string Region { get; }

    public string Service { get; }

    /// <summary>Reads the scope from an <c>Authorization</c> header such as <c>AWS4-HMAC-SHA256 Credential=AKID/date/region/service/aws4_request, …</c>.</summary>
    public static SigningScope? FromAuthorization(string? authorization)
    {
        const string marker = "Credential=";
        int start = authorization?.IndexOf(marker, StringComparison.Ordinal) ?? -1;
        if (authorization is null || start < 0)
        {
            return null;
        }

        start += marker.Length;
        int end = authorization.IndexOf(',', start);

        return FromCredential(end < 0 ? authorization.Substring(start) : authorization.Substring(start, end - start));
    }

    /// <summary>Reads the scope from a credential value: <c>AKID/date/region/service/aws4_request</c>.</summary>
    public static SigningScope? FromCredential(string? credential)
    {
        string[] parts = credential?.Split('/') ?? [];

        return parts.Length == 5 ? new SigningScope(parts[0], parts[2], parts[3]) : null;
    }

    public static void Add(IDictionary<string, string> observations, string prefix, SigningScope? scope)
    {
        observations[prefix + ".signingRegion"] = scope?.Region ?? Observation.None;
        observations[prefix + ".signingService"] = scope?.Service ?? Observation.None;
        observations[prefix + ".accessKeyId"] = scope?.AccessKeyId ?? Observation.None;
    }
}
