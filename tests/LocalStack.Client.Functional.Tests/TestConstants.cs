namespace LocalStack.Client.Functional.Tests;

internal static class TestConstants
{
    public const string LocalStackConfig = "appsettings.LocalStack.json";

    public const string LocalStackV414 = "4.14.0";
    public const string LocalStackCurrent = "2026.10.2";
    // Floci 2.5.0 OCI image index (linux/amd64 and linux/arm64).
    public const string FlociImage = "floci/floci@sha256:a0fbf944d7f338cc0856f1ef83831ea749ff2be71956eb7a7fce08fc21458e19";
    public const string LocalStackAuthTokenVariable = "LOCALSTACK_AUTH_TOKEN";

    public const string MovieTableMovieIdGsi = "MovieTableMovie-Index";
}
