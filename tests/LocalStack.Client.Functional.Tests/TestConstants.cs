namespace LocalStack.Client.Functional.Tests;

internal static class TestConstants
{
    public const string LocalStackConfig = "appsettings.LocalStack.json";

    public const string LocalStackV414 = "4.14.0";
    public const string LocalStackCurrent = "2026.10.2";
    // Floci 2.5.0 (linux/amd64).
    public const string FlociImage = "floci/floci@sha256:eb3d63d51b9d906f956787329532c6d73c5eca30fa8ccc90c2370814a668fef2";
    public const string LocalStackAuthTokenVariable = "LOCALSTACK_AUTH_TOKEN";

    public const string MovieTableMovieIdGsi = "MovieTableMovie-Index";
}
