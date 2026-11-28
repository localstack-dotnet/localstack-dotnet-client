namespace LocalStack.Client.Functional.Tests.Fixtures;

// slopwatch-ignore: SW002 Public xUnit tests and collection definitions use this fixture; remove if their fixture API changes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Public xUnit tests and collection definitions use this fixture.")]
public sealed class LocalStackFixtureCurrent : LocalStackFixtureBase
{
    public LocalStackFixtureCurrent() : base(TestContainers.LocalStackBuilder(TestConstants.LocalStackCurrent, GetAuthToken()))
    {
    }

    private static string GetAuthToken()
    {
        string? authToken = Environment.GetEnvironmentVariable(TestConstants.LocalStackAuthTokenVariable);
        if (string.IsNullOrWhiteSpace(authToken))
        {
            throw new System.InvalidOperationException($"LocalStack {TestConstants.LocalStackCurrent} needs an auth token. Set the {TestConstants.LocalStackAuthTokenVariable} environment variable, or exclude these tests with --filter \"LocalStackAuth!=Required\".");
        }

        return authToken;
    }
}
