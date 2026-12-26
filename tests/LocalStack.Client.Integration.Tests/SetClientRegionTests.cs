using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Amazon.S3.Model;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// Pins what a region change after creation does (rows B26 and KL-1 of <c>docs/reference/endpoint-behavior.md</c>). <see cref="ISessionReflection.SetClientRegion" /> keeps
/// every client that has a <c>ServiceURL</c> on that endpoint and moves only its signing region, whichever mode supplied the
/// endpoint: the <c>UseServiceUrl</c> setting, the automatic service URL of a client that rejects <c>RegionEndpoint</c>, or the
/// user's own AWS-standard endpoint. A proxy-mode client changes its <c>RegionEndpoint</c> and stays on the proxy. The one
/// remaining limit, KL-1, is a direct assignment of <c>Config.RegionEndpoint</c>, which makes the SDK clear <c>ServiceURL</c>.
/// </summary>
/// <remarks>
/// Every request is stopped after signing by <see cref="RequestCapture" />, which records the URL it would have gone to and
/// the credential scope, so nothing is sent. The cases change process environment variables through
/// <see cref="RegionTestEnvironment" />, so they run in the collection that never runs in parallel.
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class SetClientRegionTests : IDisposable
{
    private const string EmulatorHost = "region-emulator";
    private const string Emulator = "http://region-emulator:4566";
    private const string Region = "eu-central-1";
    private const string NewRegion = "ap-southeast-1";

    private readonly RegionTestEnvironment _environment = new();

    public static TheoryData<string> ExplicitModes => new() { Mode.ServiceUrlSetting, Mode.AwsStandardEndpoint };

    public void Dispose() => _environment.Dispose();

    [Theory, MemberData(nameof(ExplicitModes))]
    public async Task SetClientRegion_Should_Keep_The_Endpoint_And_Sign_With_The_New_Region_Async(string mode)
    {
        using var capture = new RequestCapture();
        using AmazonServiceClient client = CreateClient<IAmazonSimpleNotificationService>(mode);
        string? endpoint = client.Config.ServiceURL;

        new Utils.SessionReflection().SetClientRegion(client, NewRegion);
        CapturedRequest request = await capture.CaptureAsync(() => ((IAmazonSimpleNotificationService)client).CreateTopicAsync("region", TestContext.Current.CancellationToken));

        Assert.Equal(endpoint, client.Config.ServiceURL);
        Assert.Equal(NewRegion, client.Config.AuthenticationRegion);
        Assert.Equal(EmulatorHost, new Uri(request.Url).Host);
        Assert.Equal(NewRegion, request.ScopeRegion);
    }

    [Fact]
    public async Task SetClientRegion_Should_Keep_The_Automatic_Service_Url_Of_A_Client_That_Rejects_RegionEndpoint_Async()
    {
        using var capture = new RequestCapture();
        using AmazonServiceClient client = CreateClient<IAmazonIotData>(Mode.Proxy);
        string? endpoint = client.Config.ServiceURL;
        Assert.False(string.IsNullOrEmpty(endpoint));

        new Utils.SessionReflection().SetClientRegion(client, NewRegion);
        CapturedRequest request = await capture.CaptureAsync(() =>
            ((IAmazonIotData)client).PublishAsync(new Amazon.IotData.Model.PublishRequest { Topic = "region" }, TestContext.Current.CancellationToken));

        Assert.Equal(endpoint, client.Config.ServiceURL);
        Assert.Null(client.Config.RegionEndpoint);
        Assert.Equal(NewRegion, client.Config.AuthenticationRegion);
        Assert.Equal(EmulatorHost, new Uri(request.Url).Host);
        Assert.Equal(NewRegion, request.ScopeRegion);
    }

    [Fact]
    public async Task SetClientRegion_Should_Move_A_Proxy_Mode_Client_Through_The_Proxy_Async()
    {
        using var capture = new RequestCapture();
        using AmazonServiceClient client = CreateClient<IAmazonSimpleNotificationService>(Mode.Proxy);

        new Utils.SessionReflection().SetClientRegion(client, NewRegion);
        CapturedRequest request = await capture.CaptureAsync(() => ((IAmazonSimpleNotificationService)client).CreateTopicAsync("region", TestContext.Current.CancellationToken));

        Assert.Null(client.Config.ServiceURL);
        Assert.Equal(NewRegion, client.Config.RegionEndpoint?.SystemName);
        Assert.Equal(EmulatorHost, client.Config.ProxyHost);
        Assert.Equal($"sns.{NewRegion}.amazonaws.com", new Uri(request.Url).Host);
        Assert.Equal(NewRegion, request.ScopeRegion);
    }

    [Fact]
    public void SetClientRegion_Should_Sign_With_The_Base_Region_Of_A_Fips_Pseudo_Region_And_Keep_Fips_Off()
    {
        using AmazonServiceClient client = CreateClient<IAmazonSimpleNotificationService>(Mode.ServiceUrlSetting);

        new Utils.SessionReflection().SetClientRegion(client, "fips-us-east-1");

        Assert.Equal(Emulator + "/", client.Config.ServiceURL);
        Assert.Equal("us-east-1", client.Config.AuthenticationRegion);
        Assert.False(client.Config.UseFIPSEndpoint);
    }

    public static TheoryData<string, bool, bool> SigningRegionCases
    {
        get
        {
            var cases = new TheoryData<string, bool, bool>();
            foreach (string region in new[] { "fips-us-east-1", "us-gov-west-1-fips", "bedrock-fips-ca-central-1", "eu-central-1" })
            {
                cases.Add(region, true, true);
                cases.Add(region, true, false);
                cases.Add(region, false, true);
                cases.Add(region, false, false);
            }

            return cases;
        }
    }

    [Theory, MemberData(nameof(SigningRegionCases))]
    public void SetClientRegion_Should_Match_The_Signing_Region_Used_At_Creation(string region, bool useServiceUrl, bool byInterface)
    {
        // With the setting off, an AWS-standard endpoint still reaches the explicit-endpoint branch.
        if (!useServiceUrl)
        {
            RegionTestEnvironment.Set("AWS_ENDPOINT_URL", Emulator);
        }

        var config = new Config(new ConfigOptions(EmulatorHost, useSsl: false, edgePort: 4566, useServiceUrl: useServiceUrl));
        var reflection = new Utils.SessionReflection();
        using AmazonServiceClient created = Create(region);
        using AmazonServiceClient changed = Create(NewRegion);
        string? originalRegion = changed.Config.RegionEndpoint?.SystemName;

        reflection.SetClientRegion(changed, region);

        Assert.NotNull(created.Config.AuthenticationRegion);
        Assert.Equal(created.Config.AuthenticationRegion, changed.Config.AuthenticationRegion);
        Assert.Equal(Emulator + "/", changed.Config.ServiceURL);
        Assert.Equal(originalRegion, changed.Config.RegionEndpoint?.SystemName);
        Assert.False(changed.Config.UseFIPSEndpoint);

        AmazonServiceClient Create(string regionName)
        {
            var session = new Session(new SessionOptions("region-id", "region-secret", "region-token", regionName), config, reflection);
            return byInterface
                ? session.CreateClientByInterface<IAmazonSimpleNotificationService>()
                : session.CreateClientByImplementation<AmazonSimpleNotificationServiceClient>();
        }
    }

    [Theory, InlineData(Mode.Proxy), InlineData(Mode.ServiceUrlSetting)]
    public void SetClientRegion_Should_Reject_A_Region_That_Is_Not_A_Host_Label_In_Every_Mode(string mode)
    {
        using AmazonServiceClient client = CreateClient<IAmazonSimpleNotificationService>(mode);
        string? endpoint = client.Config.ServiceURL;

        Exception failure = Assert.ThrowsAny<Exception>(() => new Utils.SessionReflection().SetClientRegion(client, "bad_region"));

        // The shape differs by framework (see the next test); the SDK's exception is the same on every one.
        AmazonClientException sdkFailure = Assert.IsType<AmazonClientException>(failure is TargetInvocationException { InnerException: { } inner } ? inner : failure);
        Assert.Contains("'bad_region'", sdkFailure.Message, StringComparison.Ordinal);
        Assert.Equal(endpoint, client.Config.ServiceURL);
    }

    [Theory, InlineData(Mode.Proxy), InlineData(Mode.ServiceUrlSetting), InlineData(Mode.AwsStandardEndpoint)]
    public void SetClientRegion_Should_Keep_The_3_0_Exception_Shape_Of_This_Framework_In_Every_Mode(string mode)
    {
        // A known limit since 3.0.0: the generated path on net10+ wraps the SDK's AmazonClientException in a
        // TargetInvocationException, while the reflection path on net472 and netstandard2.0 lets it through. 4.0 keeps both
        // shapes, and every mode within one framework throws the same one; unifying them would be a deliberate change here.
        using AmazonServiceClient client = CreateClient<IAmazonSimpleNotificationService>(mode);

        Exception failure = Assert.ThrowsAny<Exception>(() => new Utils.SessionReflection().SetClientRegion(client, "bad_region"));

#if NETFRAMEWORK
        Assert.IsType<AmazonClientException>(failure);
#else
        Assert.IsType<AmazonClientException>(Assert.IsType<TargetInvocationException>(failure).InnerException);
#endif
    }

    [Theory, InlineData(Region), InlineData("")]
    public async Task SetClientRegion_Should_Give_S3_Buckets_The_New_Region_Async(string regionName)
    {
        using var capture = new RequestCapture();
        using AmazonServiceClient client = CreateClient<IAmazonS3>(Mode.ServiceUrlSetting, regionName);

        new Utils.SessionReflection().SetClientRegion(client, NewRegion);
        CapturedRequest put = await capture.CaptureAsync(() => ((IAmazonS3)client).PutBucketAsync(new PutBucketRequest { BucketName = "region-bucket" },
            TestContext.Current.CancellationToken));

        Assert.Equal(EmulatorHost, new Uri(put.Url).Host);
        Assert.Equal([NewRegion], put.LocationConstraints);
        Assert.Equal(NewRegion, put.ScopeRegion);
    }

    [Theory, MemberData(nameof(ExplicitModes))]
    public async Task Direct_RegionEndpoint_Assignment_Should_Leave_The_Emulator_Known_Limit_KL1_Async(string mode)
    {
        // KL-1: the SDK's RegionEndpoint setter clears ServiceURL, so the request names the regional AWS host and has no proxy.
        using var capture = new RequestCapture();
        using AmazonServiceClient client = CreateClient<IAmazonSimpleNotificationService>(mode);

        ((ClientConfig)client.Config).RegionEndpoint = RegionEndpoint.GetBySystemName(NewRegion);
        CapturedRequest request = await capture.CaptureAsync(() => ((IAmazonSimpleNotificationService)client).CreateTopicAsync("region", TestContext.Current.CancellationToken));

        Assert.Null(client.Config.ServiceURL);
        Assert.True(string.IsNullOrEmpty(client.Config.ProxyHost));
        Assert.Equal($"sns.{NewRegion}.amazonaws.com", new Uri(request.Url).Host);
    }

    [Fact]
    public async Task Direct_RegionEndpoint_Assignment_Should_Move_A_Client_That_Rejects_It_Off_The_Emulator_Known_Limit_KL1_Async()
    {
        // KL-1 for the automatic service URL: the SDK clears ServiceURL, and the endpoint rules name the regional AWS host.
        using var capture = new RequestCapture();
        using AmazonServiceClient client = CreateClient<IAmazonIotData>(Mode.Proxy);

        ((ClientConfig)client.Config).RegionEndpoint = RegionEndpoint.GetBySystemName(NewRegion);
        CapturedRequest request = await capture.CaptureAsync(() =>
            ((IAmazonIotData)client).PublishAsync(new Amazon.IotData.Model.PublishRequest { Topic = "region" }, TestContext.Current.CancellationToken));

        Assert.Null(client.Config.ServiceURL);
        Assert.EndsWith($".{NewRegion}.amazonaws.com", new Uri(request.Url).Host, StringComparison.Ordinal);
    }

    private AmazonServiceClient CreateClient<TClient>(string mode, string regionName = Region) where TClient : IAmazonService
    {
        if (string.Equals(mode, Mode.AwsStandardEndpoint, StringComparison.Ordinal))
        {
            RegionTestEnvironment.Set("AWS_ENDPOINT_URL", Emulator);
        }

        string host = string.Equals(mode, Mode.AwsStandardEndpoint, StringComparison.Ordinal) ? "library-endpoint" : EmulatorHost;
        var config = new Config(new ConfigOptions(host, useSsl: false, edgePort: 4566,
            useServiceUrl: string.Equals(mode, Mode.ServiceUrlSetting, StringComparison.Ordinal)));
        var session = new Session(new SessionOptions("region-id", "region-secret", "region-token", regionName), config,
            new ProfileSessionReflection(_environment.EmptyProfile()));

        return session.CreateClientByInterface<TClient>();
    }

    /// <summary>How the client gets its endpoint; theory data names them as strings.</summary>
    private static class Mode
    {
        public const string Proxy = "proxy";
        public const string ServiceUrlSetting = "service-url-setting";
        public const string AwsStandardEndpoint = "aws-standard-endpoint";
    }
}
