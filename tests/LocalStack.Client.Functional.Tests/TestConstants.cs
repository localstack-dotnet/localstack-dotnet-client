namespace LocalStack.Client.Functional.Tests;

internal static class TestConstants
{
    public const string LocalStackConfig = "appsettings.LocalStack.json";

    // Frozen token-free LocalStack image.
    public const string LocalStackV414 = "localstack/localstack:4.14.0";
    // Current LocalStack image that requires authentication.
    public const string LocalStackCurrent = "localstack/localstack:2026.11.1";
    // Floci backend image.
    public const string FlociImage = "floci/floci:2.5.0";
    public const string LocalStackAuthTokenVariable = "LOCALSTACK_AUTH_TOKEN";

    public const string MovieTableMovieIdGsi = "MovieTableMovie-Index";
}
