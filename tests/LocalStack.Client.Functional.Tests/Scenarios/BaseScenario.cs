using Amazon.Runtime;

namespace LocalStack.Client.Functional.Tests.Scenarios;

/// <summary>
/// Base for every functional scenario. Owns the service provider and, crucially, the cleanup of any
/// AWS resource a test creates.
/// </summary>
/// <remarks>
/// All scenario classes in a collection share a single emulator container, so a resource left behind by
/// one test is visible to every test that runs after it - including in other classes. That makes assertions
/// about container state (for example <c>Assert.Single</c> over <c>ListTopics</c>) order dependent, and an
/// order-dependent test is not isolated.
/// <para>
/// xUnit creates a new instance of the test class for every test method and awaits <see cref="DisposeAsync" />
/// afterwards whether the test passed or failed. Registering cleanup here therefore gives per-test teardown
/// that still runs when an assertion throws - which the previous "delete at the end of the test body" pattern
/// could not do.
/// </para>
/// </remarks>
// slopwatch-ignore: SW002 Public xUnit scenarios inherit this base; remove if the test class hierarchy changes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Public xUnit scenarios inherit this base.")]
public abstract class BaseScenario : IAsyncLifetime
{
    private readonly List<CleanupRegistration> _cleanups = [];
    private readonly Uri _hostEndpoint;

    protected BaseScenario(IEmulatorFixture emulatorFixture, string configFile = TestConstants.LocalStackConfig, bool useServiceUrl = false)
    {
        ArgumentNullException.ThrowIfNull(emulatorFixture);

        ConfigurationBuilder configurationBuilder = TestFixture.CreateConfigureAppConfiguration(configFile, emulatorFixture.HostEndpoint, useServiceUrl);
        Configuration = configurationBuilder.Build();

        IServiceCollection serviceCollection = TestFixture.CreateServiceCollection(Configuration);

        serviceCollection.AddAwsService<IAmazonS3>()
                         .AddAwsService<IAmazonDynamoDB>()
                         .AddAwsService<IAmazonSQS>()
                         .AddAwsService<IAmazonSimpleNotificationService>()
                         .AddAwsService<IAmazonCloudFormation>();

        serviceCollection.AddLogging();

        ServiceProvider = serviceCollection.BuildServiceProvider();
        _hostEndpoint = emulatorFixture.HostEndpoint;
    }

    protected IConfiguration Configuration { get; set; }

    protected ServiceProvider ServiceProvider { get; private set; }

    protected TClient GetScenarioClient<TClient>() where TClient : class, IAmazonService
    {
        TClient client = ServiceProvider.GetRequiredService<TClient>();
        AssertRoutedToEmulator(client);

        return client;
    }

    /// <summary>
    /// Fails, before any service request, unless the client's requests reach the fixture's emulator: through its explicit
    /// endpoint, or through the proxy. Call it again after a test changes a client's configuration.
    /// </summary>
    protected void AssertRoutedToEmulator(IAmazonService client)
    {
        ArgumentNullException.ThrowIfNull(client);

        var config = (ClientConfig)client.Config;

        // A client with an explicit endpoint has no proxy; check whichever one carries its requests.
        if (config.ServiceURL is { } url)
        {
            Assert.Equal(_hostEndpoint, new Uri(url));
        }
        else
        {
            Assert.Equal(_hostEndpoint.Host, config.ProxyHost);
            Assert.Equal(_hostEndpoint.Port, config.ProxyPort);
        }
    }

    public virtual ValueTask InitializeAsync()
    {
        return ValueTask.CompletedTask;
    }

    /// <summary>
    /// Removes everything the test registered, most recent first, then fails the test if anything survived.
    /// </summary>
    /// <remarks>
    /// Reverse order matters: a queue subscribed to a topic has to go before the topic it depends on.
    /// Cleanup failures are reported rather than swallowed - a leaked resource is a defect, and staying silent
    /// about it is what let the shared container drift in the first place.
    /// </remarks>
    // slopwatch-ignore: SW002 Teardown aggregates and rethrows failures so one failed cleanup cannot leave the remaining resources behind.
    [SuppressMessage("Design", "CA1031:Do not catch general exception types",
                     Justification = "Teardown must attempt every registered resource and report all failures together; narrowing the catch would let one AWS service's error abandon the rest.")]
    public virtual async ValueTask DisposeAsync()
    {
        List<Exception>? failures = null;

        for (int index = _cleanups.Count - 1; index >= 0; index--)
        {
            CleanupRegistration registration = _cleanups[index];

            try
            {
                await registration.Cleanup().ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                (failures ??= []).Add(new System.InvalidOperationException($"Failed to clean up '{registration.ResourceId}'.", exception));
            }
        }

        _cleanups.Clear();
        await ServiceProvider.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);

        if (failures is not null)
        {
            throw new AggregateException(
                "Test resources were left behind. Scenario classes share one emulator container per collection, so a leak makes later tests order dependent.",
                failures);
        }
    }

    /// <summary>
    /// Registers a resource to be removed after the current test, whatever its outcome.
    /// </summary>
    /// <param name="resourceId">Identifier used both for de-registration and for cleanup failure messages.</param>
    /// <param name="cleanup">The removal call.</param>
    protected void TrackForCleanup(string resourceId, Func<Task> cleanup)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(resourceId);
        ArgumentNullException.ThrowIfNull(cleanup);

        _cleanups.Add(new CleanupRegistration(resourceId, cleanup));
    }

    /// <summary>
    /// Drops a registration because the test removed the resource itself - deletion being the behaviour under
    /// test - so teardown does not try to delete it twice.
    /// </summary>
    protected void UntrackCleanup(string resourceId)
    {
        _cleanups.RemoveAll(registration => string.Equals(registration.ResourceId, resourceId, StringComparison.Ordinal));
    }

    private sealed record CleanupRegistration(string ResourceId, Func<Task> Cleanup);
}
