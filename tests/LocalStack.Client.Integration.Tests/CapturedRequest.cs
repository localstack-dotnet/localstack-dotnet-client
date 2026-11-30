using System.Collections.Generic;

namespace LocalStack.Client.Integration.Tests;

/// <summary>What <see cref="RequestCapture" /> saw of one request: the URL, the body's S3 location constraints and the credential scope region.</summary>
internal sealed record CapturedRequest(string Url, IReadOnlyList<string> LocationConstraints, string? ScopeRegion);
