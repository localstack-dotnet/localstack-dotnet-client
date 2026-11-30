namespace LocalStack.Client.Functional.Tests;

internal static class TestConstants
{
    public const string LocalStackConfig = "appsettings.LocalStack.json";

    // LocalStack 4.14.0 multi-platform image index (linux/amd64 and linux/arm64).
    public const string LocalStackV414 = "localstack/localstack:4.14.0@sha256:3ebc37595918b8accb852f8048fef2aff047d465167edd655528065b07bc364a";
    // LocalStack 2026.11.1 multi-platform image index (linux/amd64 and linux/arm64).
    public const string LocalStackCurrent = "localstack/localstack:2026.11.1@sha256:731df9eb676c93f8f03e3dc14bb0f1b96ba6e77e0b0f5c46f730189686a80f56";
    // Floci 2.5.0 multi-platform image index (linux/amd64 and linux/arm64).
    public const string FlociImage = "floci/floci:2.5.0@sha256:a0fbf944d7f338cc0856f1ef83831ea749ff2be71956eb7a7fce08fc21458e19";
    public const string LocalStackAuthTokenVariable = "LOCALSTACK_AUTH_TOKEN";

    public const string MovieTableMovieIdGsi = "MovieTableMovie-Index";
}
