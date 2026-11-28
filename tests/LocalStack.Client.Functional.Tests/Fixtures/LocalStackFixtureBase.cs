namespace LocalStack.Client.Functional.Tests.Fixtures;

// slopwatch-ignore: SW002 Public xUnit fixture classes derive from this base; remove if their public base changes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Public xUnit fixture classes derive from this base.")]
public abstract class LocalStackFixtureBase : IAsyncLifetime, ILocalStackFixture
{
    protected LocalStackFixtureBase(LocalStackBuilder localStackBuilder)
    {
        ArgumentNullException.ThrowIfNull(localStackBuilder);

        LocalStackContainer = localStackBuilder.Build();
    }

    public LocalStackContainer LocalStackContainer { get; }

    public async Task InitializeAsync()
    {
        await LocalStackContainer.StartAsync().ConfigureAwait(false);
    }

    public async Task DisposeAsync()
    {
        await LocalStackContainer.StopAsync().ConfigureAwait(false);
    }
}
