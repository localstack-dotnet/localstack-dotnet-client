using System.Threading;
using System.Threading.Tasks;
using Amazon.S3.Model;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// Pins the S3 bucket region of the clients the library builds (rows B27 and B28 of <c>docs/reference/endpoint-behavior.md</c>): with an explicit endpoint, PutBucket without a
/// region of its own creates the bucket in the library's region, and DeleteBucket signs with it, whatever the ambient
/// <c>AWS_REGION</c>; a choice the request makes itself is kept, and the plain AWS SDK client is untouched.
/// </summary>
/// <remarks>
/// Every request goes to a <see cref="RequestCapture" />, so nothing is sent. The cases change process environment
/// variables through <see cref="RegionTestEnvironment" />, so they run in the collection that never runs in parallel.
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class S3BucketRegionTests : IDisposable
{
    private const string Emulator = "http://s3-emulator:4566";
    private const string Region = "eu-central-1";
    private const string AmbientRegion = "eu-west-2";
    private const string Bucket = "region-bucket";

    private readonly RegionTestEnvironment _environment = new();

    public static TheoryData<string, bool> ExplicitModes => new()
    {
        { Mode.ServiceUrlSetting, false }, { Mode.ServiceUrlSetting, true }, { Mode.AwsStandardEndpoint, false }, { Mode.AwsStandardEndpoint, true },
    };

    public void Dispose() => _environment.Dispose();

    [Theory, MemberData(nameof(ExplicitModes))]
    public async Task PutBucket_Should_Create_The_Bucket_In_The_Library_Region_With_An_Explicit_Endpoint_Async(string mode, bool ambientRegion)
    {
        RegionTestEnvironment.SetAmbientRegion(ambientRegion ? AmbientRegion : null);
        using var capture = new RequestCapture();
        using AmazonS3Client s3 = CreateLibraryClient(mode, Region);

        CapturedRequest put = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));

        Assert.Equal([Region], put.LocationConstraints);
        Assert.Equal(Region, put.ScopeRegion);
    }

    [Theory, MemberData(nameof(ExplicitModes))]
    public async Task DeleteBucket_Should_Sign_With_The_Library_Region_With_An_Explicit_Endpoint_Async(string mode, bool ambientRegion)
    {
        RegionTestEnvironment.SetAmbientRegion(ambientRegion ? AmbientRegion : null);
        using var capture = new RequestCapture();
        using AmazonS3Client s3 = CreateLibraryClient(mode, Region);

        CapturedRequest delete = await capture.CaptureAsync(() => s3.DeleteBucketAsync(new DeleteBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));

        Assert.Equal(Region, delete.ScopeRegion);
    }

    [Theory]
    [InlineData("us-east-1", null)]
    [InlineData("eu-west-1", "EU")]
    [InlineData("ap-southeast-2", "ap-southeast-2")]
    public async Task PutBucket_Should_Map_The_Library_Region_As_The_Sdk_Does_Async(string region, string? constraint)
    {
        using var capture = new RequestCapture();
        using AmazonS3Client s3 = CreateLibraryClient(Mode.ServiceUrlSetting, region);

        CapturedRequest put = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));

        Assert.Equal(constraint is null ? [] : [constraint], put.LocationConstraints);
        Assert.Equal(region, put.ScopeRegion);
    }

    [Fact]
    public async Task PutBucket_Should_Keep_A_Region_The_Request_Chooses_Async()
    {
        using var capture = new RequestCapture();
        using AmazonS3Client s3 = CreateLibraryClient(Mode.ServiceUrlSetting, Region);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        CapturedRequest named = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket, BucketRegionName = "us-west-2" }, cancellationToken));
        CapturedRequest optedOut = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket, UseClientRegion = false }, cancellationToken));
        CapturedRequest configured = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest
        {
            BucketName = Bucket, PutBucketConfiguration = new PutBucketConfiguration { LocationConstraint = Amazon.S3.BucketLocationConstraint.FindValue("sa-east-1") },
        }, cancellationToken));
        CapturedRequest region = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket, BucketRegion = Amazon.S3.S3Region.USWest1 },
            cancellationToken));
        // A directory-bucket location: the SDK writes no constraint for it, so a handler that filled one would show here.
        CapturedRequest located = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest
        {
            BucketName = Bucket,
            PutBucketConfiguration = new PutBucketConfiguration
            {
                Location = new Amazon.S3.Model.LocationInfo { Name = "usw2-az1", Type = Amazon.S3.LocationType.AvailabilityZone },
            },
        }, cancellationToken));

        Assert.Equal(["us-west-2"], named.LocationConstraints);
        Assert.Empty(optedOut.LocationConstraints);
        Assert.Equal(["sa-east-1"], configured.LocationConstraints);
        Assert.Equal(["us-west-1"], region.LocationConstraints);
        Assert.Empty(located.LocationConstraints);
    }

    [Theory]
    [InlineData("BucketRegion")]
    [InlineData("BucketRegionName")]
    [InlineData("UseClientRegion")]
    [InlineData("Location")]
    [InlineData("LocationConstraint")]
    public async Task PutBucket_Should_Leave_A_Request_Alone_That_Opts_Out_Async(string optOut)
    {
        // The sent body cannot show every opt-out: the SDK prefers BucketRegion to a BucketRegionName that the handler wrote.
        var configuration = new PutBucketConfiguration();
        var request = new PutBucketRequest { BucketName = Bucket };
        switch (optOut)
        {
            case "BucketRegion": request.BucketRegion = Amazon.S3.S3Region.USWest1; break;
            case "BucketRegionName": request.BucketRegionName = "us-west-2"; break;
            case "UseClientRegion": request.UseClientRegion = false; break;
            case "Location":
                configuration.Location = new Amazon.S3.Model.LocationInfo { Name = "usw2-az1", Type = Amazon.S3.LocationType.AvailabilityZone };
                request.PutBucketConfiguration = configuration;
                break;
            default:
                configuration.LocationConstraint = Amazon.S3.BucketLocationConstraint.FindValue("sa-east-1");
                request.PutBucketConfiguration = configuration;
                break;
        }

        string? chosen = request.BucketRegionName;
        using var capture = new RequestCapture();
        using AmazonS3Client s3 = CreateLibraryClient(Mode.ServiceUrlSetting, Region);

        await capture.CaptureAsync(() => s3.PutBucketAsync(request, TestContext.Current.CancellationToken));

        Assert.Equal(chosen, request.BucketRegionName);
    }

    [Fact]
    public async Task Proxy_Mode_Should_Keep_The_Sdk_Region_From_RegionEndpoint_Async()
    {
        RegionTestEnvironment.SetAmbientRegion(AmbientRegion);
        using var capture = new RequestCapture();
        using AmazonS3Client s3 = CreateLibraryClient(Mode.Proxy, Region);

        CapturedRequest put = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));
        CapturedRequest delete = await capture.CaptureAsync(() => s3.DeleteBucketAsync(new DeleteBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));

        Assert.Equal([Region], put.LocationConstraints);
        Assert.Equal(Region, put.ScopeRegion);
        Assert.Equal(Region, delete.ScopeRegion);
    }

    [Fact]
    public async Task Plain_Sdk_Client_Should_Keep_The_Sdk_Behavior_Async()
    {
        using var capture = new RequestCapture();
        // A library client first, so that whatever the library registers process-wide is in place.
        using AmazonS3Client library = CreateLibraryClient(Mode.ServiceUrlSetting, Region);
        using var plain = new AmazonS3Client(new BasicAWSCredentials("plain-id", "plain-secret"), new AmazonS3Config
        {
            ServiceURL = Emulator, AuthenticationRegion = Region, ForcePathStyle = true, Profile = _environment.EmptyProfile(),
        });

        CapturedRequest put = await capture.CaptureAsync(() => plain.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));

        // The SDK reads the bucket region from the endpoint URL, then the (empty) ambient region: no constraint.
        Assert.Empty(put.LocationConstraints);
        Assert.Equal(Region, put.ScopeRegion);
    }

    [Fact]
    public async Task Profile_Region_Should_Reach_The_Plain_Sdk_But_Not_The_Library_Async()
    {
        // A developer's default profile region is ambient too: the plain SDK takes the bucket region from it with an explicit
        // endpoint, while the library's handler keeps RegionName. The profile is the scope's temporary file, never the user's.
        _environment.SetDefaultProfileRegion(AmbientRegion);
        using var capture = new RequestCapture();
        using AmazonS3Client library = CreateLibraryClient(Mode.ServiceUrlSetting, Region);
        using var plain = new AmazonS3Client(new BasicAWSCredentials("plain-id", "plain-secret"), new AmazonS3Config
        {
            ServiceURL = Emulator, AuthenticationRegion = Region, ForcePathStyle = true, Profile = _environment.EmptyProfile(),
        });
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        CapturedRequest fromPlain = await capture.CaptureAsync(() => plain.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, cancellationToken));
        CapturedRequest fromLibrary = await capture.CaptureAsync(() => library.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, cancellationToken));

        Assert.Equal([AmbientRegion], fromPlain.LocationConstraints);
        Assert.Equal([Region], fromLibrary.LocationConstraints);
    }

    [Theory]
    [InlineData(Region, Region)]
    [InlineData(null, "us-east-1")]
    [InlineData("us-east-1", "us-east-1")]
    public async Task Identical_Settings_Should_Send_What_The_Plain_Sdk_Sends_Async(string? ambientRegion, string libraryRegion)
    {
        // Rows (a), (b) and (c): AWS_ENDPOINT_URL_S3 names the emulator and the library's region equals the ambient one, if any.
        RegionTestEnvironment.SetAmbientRegion(ambientRegion);
        RegionTestEnvironment.Set("AWS_ENDPOINT_URL_S3", Emulator);
        using var capture = new RequestCapture();
        using AmazonS3Client library = CreateLibraryClient(Mode.Proxy, libraryRegion);
        using var plain = new AmazonS3Client(new BasicAWSCredentials("plain-id", "plain-secret"),
            new AmazonS3Config { ForcePathStyle = true, Profile = _environment.EmptyProfile() });
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        foreach (Func<IAmazonS3, Task> call in new Func<IAmazonS3, Task>[]
                 {
                     s3 => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, cancellationToken),
                     s3 => s3.DeleteBucketAsync(new DeleteBucketRequest { BucketName = Bucket }, cancellationToken),
                 })
        {
            CapturedRequest fromLibrary = await capture.CaptureAsync(() => call(library));
            CapturedRequest fromPlain = await capture.CaptureAsync(() => call(plain));

            Assert.Equal(fromPlain.Url, fromLibrary.Url);
            Assert.Equal(fromPlain.LocationConstraints, fromLibrary.LocationConstraints);
            Assert.Equal(fromPlain.ScopeRegion, fromLibrary.ScopeRegion);
        }
    }

    private AmazonS3Client CreateLibraryClient(string mode, string region)
    {
        if (string.Equals(mode, Mode.AwsStandardEndpoint, StringComparison.Ordinal))
        {
            RegionTestEnvironment.Set("AWS_ENDPOINT_URL_S3", Emulator);
        }

        string host = string.Equals(mode, Mode.AwsStandardEndpoint, StringComparison.Ordinal) ? "library-endpoint" : "s3-emulator";
        var config = new Config(new ConfigOptions(host, useSsl: false, edgePort: 4566, useServiceUrl: string.Equals(mode, Mode.ServiceUrlSetting, StringComparison.Ordinal)));
        var session = new Session(new SessionOptions("region-id", "region-secret", "region-token", region), config,
            new ProfileSessionReflection(_environment.EmptyProfile()));
        return (AmazonS3Client)session.CreateClientByInterface<IAmazonS3>();
    }

    /// <summary>How the library client gets its endpoint; theory data names them as strings.</summary>
    private static class Mode
    {
        public const string Proxy = "proxy";
        public const string ServiceUrlSetting = "service-url-setting";
        public const string AwsStandardEndpoint = "aws-standard-endpoint";
    }
}
