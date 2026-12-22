using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Amazon.S3.Model;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// Pins what <see cref="ISessionReflection.SetClientRegion" /> does after creation: a client that has a <c>ServiceURL</c>
/// stays on that endpoint and moves only its signing region, with the region creation would have used, and an invalid region
/// throws and changes nothing. The 3.0 comparison covers proxy mode and a direct assignment of <c>Config.RegionEndpoint</c>.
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

    public void Dispose() => _environment.Dispose();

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

    [Theory, InlineData(Mode.Proxy), InlineData(Mode.ServiceUrlSetting), InlineData(Mode.AwsStandardEndpoint)]
    public void SetClientRegion_Should_Keep_The_3_0_Exception_Shape_Of_This_Framework_In_Every_Mode(string mode)
    {
        // A known limit since 3.0.0: the generated path on net10+ wraps the SDK's AmazonClientException in a
        // TargetInvocationException, while the reflection path on net472 and netstandard2.0 lets it through. 3.1 keeps both
        // shapes, and every mode within one framework throws the same one; unifying them would be a deliberate change here.
        using AmazonServiceClient client = CreateClient<IAmazonSimpleNotificationService>(mode);
        string? endpoint = client.Config.ServiceURL;

        Exception failure = Assert.ThrowsAny<Exception>(() => new Utils.SessionReflection().SetClientRegion(client, "bad_region"));

#if NETFRAMEWORK
        AmazonClientException sdkFailure = Assert.IsType<AmazonClientException>(failure);
#else
        AmazonClientException sdkFailure = Assert.IsType<AmazonClientException>(Assert.IsType<TargetInvocationException>(failure).InnerException);
#endif
        Assert.Contains("'bad_region'", sdkFailure.Message, StringComparison.Ordinal);
        Assert.Equal(endpoint, client.Config.ServiceURL);
    }

    [Fact]
    public async Task SetClientRegion_Should_Give_S3_Buckets_The_New_Region_Async()
    {
        using var capture = new RequestCapture();
        using AmazonServiceClient client = CreateClient<IAmazonS3>(Mode.ServiceUrlSetting);

        new Utils.SessionReflection().SetClientRegion(client, NewRegion);
        CapturedRequest put = await capture.CaptureAsync(() => ((IAmazonS3)client).PutBucketAsync(new PutBucketRequest { BucketName = "region-bucket" },
            TestContext.Current.CancellationToken));

        Assert.Equal(EmulatorHost, new Uri(put.Url).Host);
        Assert.Equal([NewRegion], put.LocationConstraints);
        Assert.Equal(NewRegion, put.ScopeRegion);
    }

    private AmazonServiceClient CreateClient<TClient>(string mode) where TClient : IAmazonService
    {
        if (string.Equals(mode, Mode.AwsStandardEndpoint, StringComparison.Ordinal))
        {
            RegionTestEnvironment.Set("AWS_ENDPOINT_URL", Emulator);
        }

        string host = string.Equals(mode, Mode.AwsStandardEndpoint, StringComparison.Ordinal) ? "library-endpoint" : EmulatorHost;
        var config = new Config(new ConfigOptions(host, useSsl: false, edgePort: 4566,
            useServiceUrl: string.Equals(mode, Mode.ServiceUrlSetting, StringComparison.Ordinal)));
        var session = new Session(new SessionOptions("region-id", "region-secret", "region-token", Region), config,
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
