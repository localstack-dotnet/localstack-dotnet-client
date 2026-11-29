using System.Collections.Generic;

namespace LocalStack.Client.Integration.Tests;

/// <summary>What <see cref="CapturingS3Transport" /> saw of one S3 request: the URL, the body's location constraints and the credential scope region.</summary>
internal sealed record CapturedS3Request(string Url, IReadOnlyList<string> LocationConstraints, string? ScopeRegion);
