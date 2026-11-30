namespace LocalStack.Client.Functional.Tests;

internal static class TestConstants
{
    public const string LocalStackConfig = "appsettings.LocalStack.json";

    // LocalStack 4.14.0.
    public const string LocalStackV414 = "localstack/localstack:4.14.0";
    // LocalStack 2026.11.1.
    public const string LocalStackCurrent = "localstack/localstack:2026.11.1";
    // Floci 2.5.0.
    public const string FlociImage = "floci/floci:2.5.0";
    public const string LocalStackAuthTokenVariable = "LOCALSTACK_AUTH_TOKEN";

    public const string MovieTableMovieIdGsi = "MovieTableMovie-Index";
}
