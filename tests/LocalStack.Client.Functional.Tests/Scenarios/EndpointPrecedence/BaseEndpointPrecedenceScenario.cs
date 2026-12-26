namespace LocalStack.Client.Functional.Tests.Scenarios.EndpointPrecedence;

/// <summary>
/// Runs the endpoint precedence probe for each case and factory: emulator A is the Client's configured endpoint and
/// emulator B is what the AWS-standard endpoint settings name, with an ambient <c>AWS_REGION</c> that must not sign. In the
/// identical cases the environment names A and the Client's region, as Aspire Hosting 17.0 does, and a plain SDK client agrees.
/// </summary>
// slopwatch-ignore: SW002 Public xUnit scenarios inherit this shared test.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "Public xUnit scenarios inherit this test.")]
public abstract class BaseEndpointPrecedenceScenario
{
    private const string SuccessMessage = "Endpoint precedence probe passed";

    private static readonly string[] CaseNames =
    [
        "p1-global", "p2-service", "p3-both", "p4-profile", "p5-ignore", "p6-empty", "p7-empty-service", "p8-service-url", "p9-default", "p11-fips",
        "p11-dualstack", "p12-identical-region", "identical", "identical-service",
    ];

    private readonly Func<Task<ProbeNetwork>> _getNetwork;
    private readonly SecondEmulatorFixture _emulatorB;

    private protected BaseEndpointPrecedenceScenario(Func<Task<ProbeNetwork>> getNetwork, SecondEmulatorFixture emulatorB)
    {
        _getNetwork = getNetwork;
        _emulatorB = emulatorB ?? throw new ArgumentNullException(nameof(emulatorB));
    }

    public static TheoryData<string, string> Cases
    {
        get
        {
            var cases = new TheoryData<string, string>();
            foreach (string caseName in CaseNames)
            {
                cases.Add(caseName, "di");
                cases.Add(caseName, "standalone");
            }

            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public async Task Endpoint_Precedence_Case_Should_Reach_The_Expected_Emulator_And_Sign_With_RegionName(string caseName, string factory)
    {
        ProbeNetwork probeNetwork = await _getNetwork().ConfigureAwait(true);
        await _emulatorB.ConnectAsync(probeNetwork).ConfigureAwait(true);
        string hostA = probeNetwork.Emulator.Name.TrimStart('/');
        string endpointA = $"http://{hostA}:4566";
        string endpointB = $"http://{_emulatorB.Host}:4566";

        // Outside the identical cases, a region that differs from the Client's RegionName, so a request signed with it is visible.
        bool isIdentical = caseName is "identical" or "identical-service";
        string ambientRegion = isIdentical ? "eu-central-1" : "us-west-2";

        ContainerBuilder builder = ProbeContainer.Create(probeNetwork, "LocalStack.Client.EndpointPrecedenceProbe", SuccessMessage,
                caseName, factory, Guid.NewGuid().ToString("N"))
            .WithEnvironment("HOME", "/tmp")
            .WithEnvironment("AWS_EC2_METADATA_DISABLED", "true")
            .WithEnvironment("AWS_ACCESS_KEY_ID", "test")
            .WithEnvironment("AWS_SECRET_ACCESS_KEY", "test")
            .WithEnvironment("AWS_SESSION_TOKEN", "test")
            .WithEnvironment("AWS_REGION", ambientRegion)
            .WithEnvironment("LocalStack__UseLocalStack", "true")
            .WithEnvironment("LocalStack__Config__LocalStackHost", hostA)
            .WithEnvironment("LocalStack__Config__EdgePort", "4566")
            .WithEnvironment("LocalStack__Config__UseSsl", "false")
            .WithEnvironment("LocalStack__Session__RegionName", "eu-central-1")
            .WithEnvironment("PROBE_ENDPOINT_B", endpointB);

        builder = caseName switch
        {
            "p1-global" => builder.WithEnvironment("AWS_ENDPOINT_URL", endpointB),
            "p2-service" => builder.WithEnvironment("AWS_ENDPOINT_URL_S3", endpointB),
            "p3-both" => builder.WithEnvironment("AWS_ENDPOINT_URL", endpointA).WithEnvironment("AWS_ENDPOINT_URL_S3", endpointB),
            "p4-profile" => builder.WithResourceMapping(Encoding.UTF8.GetBytes($"[default]\nendpoint_url = {endpointB}\n"), FilePath.Of("/tmp/.aws/config")),
            "p5-ignore" => builder.WithEnvironment("AWS_ENDPOINT_URL", endpointB).WithEnvironment("AWS_IGNORE_CONFIGURED_ENDPOINT_URLS", "true"),
            "p6-empty" => builder.WithEnvironment("AWS_ENDPOINT_URL", string.Empty),
            "p7-empty-service" => builder.WithEnvironment("AWS_ENDPOINT_URL", endpointB).WithEnvironment("AWS_ENDPOINT_URL_S3", string.Empty),
            "p11-fips" => builder.WithEnvironment("AWS_ENDPOINT_URL", endpointA).WithEnvironment("AWS_USE_FIPS_ENDPOINT", "true"),
            "p11-dualstack" => builder.WithEnvironment("AWS_ENDPOINT_URL", endpointA).WithEnvironment("AWS_USE_DUALSTACK_ENDPOINT", "true"),
            "p12-identical-region" or "identical" => builder.WithEnvironment("AWS_ENDPOINT_URL", endpointA),
            "identical-service" => builder.WithEnvironment("AWS_ENDPOINT_URL", endpointA).WithEnvironment("AWS_ENDPOINT_URL_S3", endpointA),
            // P8 sets LocalStack:Config:UseServiceUrl through the environment, as an application would.
            "p8-service-url" => builder.WithEnvironment("LocalStack__Config__UseServiceUrl", "true"),
            // p9 configures nothing AWS-standard.
            _ => builder,
        };

        if (isIdentical)
        {
            // The library and the plain SDK clients have the same credentials, as Aspire Hosting sets them.
            builder = builder.WithEnvironment("LocalStack__Session__AwsAccessKeyId", "test")
                             .WithEnvironment("LocalStack__Session__AwsAccessKey", "test")
                             .WithEnvironment("LocalStack__Session__AwsSessionToken", "test");
        }

        await ProbeContainer.RunAsync(builder, SuccessMessage, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }
}
