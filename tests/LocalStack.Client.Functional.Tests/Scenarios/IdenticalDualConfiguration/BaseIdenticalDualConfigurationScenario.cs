namespace LocalStack.Client.Functional.Tests.Scenarios.IdenticalDualConfiguration;

/// <summary>Verifies the identical Client and AWS SDK configuration contract used by Aspire Hosting 17.0.</summary>
// slopwatch-ignore: SW002 Public xUnit scenarios inherit this shared test.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Public xUnit scenarios inherit this test.")]
public abstract class BaseIdenticalDualConfigurationScenario
{
    private readonly Func<Task<ProbeNetwork>> _getNetwork;

    private protected BaseIdenticalDualConfigurationScenario(Func<Task<ProbeNetwork>> getNetwork)
    {
        _getNetwork = getNetwork;
    }

    [Theory]
    [InlineData("di", false)]
    [InlineData("di", true)]
    [InlineData("standalone", false)]
    [InlineData("standalone", true)]
    public async Task Identical_Environment_Configuration_Should_Reach_The_Selected_Emulator(string mode, bool serviceEndpoint)
    {
        ProbeNetwork probeNetwork = await _getNetwork().ConfigureAwait(true);
        string host = probeNetwork.Emulator.Name.TrimStart('/');
        string endpoint = $"http://{host}:4566";
        string suffix = Guid.NewGuid().ToString("N");

        ContainerBuilder builder = ProbeContainer.Create(probeNetwork, "LocalStack.Client.DualConfigurationProbe", "Dual configuration probe passed",
                mode, $"dual-config-{suffix}", $"dual-config-{suffix}", serviceEndpoint.ToString(CultureInfo.InvariantCulture))
            .WithEnvironment("HOME", "/tmp")
            .WithEnvironment("AWS_EC2_METADATA_DISABLED", "true")
            .WithEnvironment("AWS_ACCESS_KEY_ID", "test")
            .WithEnvironment("AWS_SECRET_ACCESS_KEY", "test")
            .WithEnvironment("AWS_SESSION_TOKEN", "test")
            .WithEnvironment("AWS_REGION", "eu-central-1")
            .WithEnvironment("AWS_ENDPOINT_URL", endpoint)
            .WithEnvironment("LocalStack__UseLocalStack", "true")
            .WithEnvironment("LocalStack__Config__LocalStackHost", host)
            .WithEnvironment("LocalStack__Config__EdgePort", "4566")
            .WithEnvironment("LocalStack__Config__UseSsl", "false")
            .WithEnvironment("LocalStack__Config__UseLegacyPorts", "false")
            .WithEnvironment("LocalStack__Session__AwsAccessKeyId", "test")
            .WithEnvironment("LocalStack__Session__AwsAccessKey", "test")
            .WithEnvironment("LocalStack__Session__AwsSessionToken", "test")
            .WithEnvironment("LocalStack__Session__RegionName", "eu-central-1");

        if (serviceEndpoint)
        {
            builder = builder.WithEnvironment("AWS_ENDPOINT_URL_S3", endpoint);
        }

        await ProbeContainer.RunAsync(builder, "Dual configuration probe passed", TestContext.Current.CancellationToken).ConfigureAwait(true);
    }
}
