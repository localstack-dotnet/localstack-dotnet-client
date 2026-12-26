using System.Threading;
using System.Threading.Tasks;
using Amazon.Bedrock.Model;
using Amazon.BedrockRuntime.Model;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// The AWS SDK prefers a Bedrock API key from the environment to the credentials that a client is created with. That key is a real one, so a
/// client for the emulator must not send it.
/// </summary>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class BedrockTokenTests : IDisposable
{
    private const string EmulatorHost = "emulator-host";
    private const string SessionKey = "session-id";

    private readonly RegionTestEnvironment _environment = new();

    public BedrockTokenTests()
    {
        RegionTestEnvironment.Set("AWS_BEARER_TOKEN_BEDROCK", "invented-token");
    }

    public void Dispose() => _environment.Dispose();

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Bedrock_Clients_Should_Sign_With_The_Session_Credentials_When_The_Environment_Has_A_Token_Async(bool useServiceUrl, bool useSsl)
    {
        ISession session = CreateSession(useServiceUrl, useSsl);
        using var capture = new RequestCapture();
        using AmazonServiceClient bedrock = session.CreateClientByInterface<IAmazonBedrock>();
        using AmazonServiceClient runtime = session.CreateClientByInterface<IAmazonBedrockRuntime>();

        CapturedRequest list = await capture.CaptureAsync(() => ListModelsAsync(bedrock));
        CapturedRequest invoke = await capture.CaptureAsync(() => ConverseAsync(runtime));

        Assert.Equal(SessionKey, list.AccessKeyId);
        Assert.Equal(SessionKey, invoke.AccessKeyId);
    }

    [Fact]
    public async Task Direct_RegionEndpoint_Assignment_Should_Not_Take_The_Token_To_Aws_Async()
    {
        // The known limit of a direct assignment: the request names the regional AWS host.
        using var capture = new RequestCapture();
        using AmazonServiceClient runtime = CreateSession(useServiceUrl: false, useSsl: true).CreateClientByInterface<IAmazonBedrockRuntime>();
        ((ClientConfig)runtime.Config).RegionEndpoint = RegionEndpoint.EUWest1;

        CapturedRequest invoke = await capture.CaptureAsync(() => ConverseAsync(runtime));

        Assert.Equal("bedrock-runtime.eu-west-1.amazonaws.com", new Uri(invoke.Url).Host);
        Assert.Equal(SessionKey, invoke.AccessKeyId);
    }

    private static ISession CreateSession(bool useServiceUrl, bool useSsl)
    {
        var options = new ConfigOptions(EmulatorHost, useSsl, edgePort: 4566, useServiceUrl: useServiceUrl);

        return SessionStandalone.Init()
            .WithSessionOptions(new SessionOptions(SessionKey, "session-secret", "session-token", "eu-central-1"))
            .WithConfigurationOptions(options)
            .Create();
    }

    private static Task<ListFoundationModelsResponse> ListModelsAsync(AmazonServiceClient client) =>
        ((IAmazonBedrock)client).ListFoundationModelsAsync(new ListFoundationModelsRequest(), TestContext.Current.CancellationToken);

    private static Task<ConverseResponse> ConverseAsync(AmazonServiceClient client) =>
        ((IAmazonBedrockRuntime)client).ConverseAsync(new ConverseRequest { ModelId = "amazon.titan" }, TestContext.Current.CancellationToken);
}
