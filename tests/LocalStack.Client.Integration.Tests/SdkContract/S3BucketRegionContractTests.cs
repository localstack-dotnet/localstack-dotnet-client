using System.Threading.Tasks;
using Amazon.S3.Model;
using LocalStack.Client.Utils;

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>
/// Pins what the library's S3 bucket-region handler (<see cref="S3BucketRegion" />, ADR 0005) needs from the AWS SDK: each
/// <c>AWSSDK.S3</c> member it reaches by name, and the SDK defect it works around. When a member moves, the handler's
/// failsafe falls back to the AWS SDK's own behavior. <see cref="S3BucketRegionTests" /> fails when the client type, the
/// pipeline order or an SDK region rule changes.
/// </summary>
/// <remarks>
/// <para>
/// The scheduled AWS SDK canary runs these tests on the floating <c>AwsSetupTrack=latest</c> Core and Setup. <c>AWSSDK.S3</c>
/// itself moves only when the catalog moves, so the catalog refresh must run them too.
/// </para>
/// <para>
/// The request goes to a <see cref="RequestCapture" />, so nothing is sent; the environment is isolated by
/// <see cref="RegionTestEnvironment" />.
/// </para>
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class S3BucketRegionContractTests : IDisposable
{
    private const string Emulator = "http://s3-emulator:4566";
    private const string Region = "eu-central-1";
    private const string Bucket = "contract-bucket";

    private readonly RegionTestEnvironment _environment = new();

    public void Dispose() => _environment.Dispose();

    [Fact]
    public void Library_Members_Should_Resolve_Every_Member_On_This_AWSSDK_S3()
    {
        // The members implementation this TFM ships: UnsafeAccessor on net10+, reflection on net472.
#if NET10_0_OR_GREATER
        var members = new S3BucketRequestAccessors();
#else
        var members = new S3BucketRequestReflection();
#endif
        var put = new PutBucketRequest { BucketName = Bucket, PutBucketConfiguration = new PutBucketConfiguration() };
        var delete = new DeleteBucketRequest { BucketName = Bucket };

        Assert.True(members.TryGetPutBucket(put, out bool putUsesClientRegion, out string? regionName, out bool putChosen), "PutBucketRequest members did not resolve.");
        Assert.True(members.TrySetPutBucketRegionName(put, Region), "PutBucketRequest.BucketRegionName did not resolve for writing.");
        Assert.True(members.TryGetDeleteBucket(delete, out bool deleteUsesClientRegion, out bool deleteChosen), "DeleteBucketRequest members did not resolve.");
        Assert.True(members.TrySetDeleteBucketUseClientRegion(delete, value: false), "DeleteBucketRequest.UseClientRegion did not resolve for writing.");

        Assert.True(putUsesClientRegion);
        Assert.Null(regionName);
        Assert.False(putChosen);
        Assert.Equal(Region, put.BucketRegionName);
        Assert.True(deleteUsesClientRegion);
        Assert.False(deleteChosen);
        Assert.False(delete.UseClientRegion);
    }

    [Fact]
    public async Task Sdk_Should_Still_Ignore_AuthenticationRegion_For_The_PutBucket_Region_Async()
    {
        // Removal condition (ADR 0005): remove the handler when https://github.com/aws/aws-sdk-net/issues/4608 is fixed in
        // the pinned SDK and this contract test fails.
        using var capture = new RequestCapture();
        // A library client first, so that the handler the library registers process-wide is in place.
        using AmazonServiceClient library = SessionStandalone.Init().WithConfigurationOptions(new ConfigOptions(useServiceUrl: true)).Create().CreateClientByInterface<IAmazonS3>();
        using var plain = new AmazonS3Client(new BasicAWSCredentials("plain-id", "plain-secret"), new AmazonS3Config
        {
            ServiceURL = Emulator, AuthenticationRegion = Region, ForcePathStyle = true, Profile = _environment.EmptyProfile(),
        });

        CapturedRequest put = await capture.CaptureAsync(() => plain.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));

        Assert.True(put.LocationConstraints.Count == 0,
            $"A plain AWS SDK client now sends LocationConstraint [{string.Join(", ", put.LocationConstraints)}] with an explicit endpoint. " +
            "Either the library's handler changed a client it did not build, or the SDK changed: remove S3BucketRegion if https://github.com/aws/aws-sdk-net/issues/4608 is fixed in the pinned SDK (ADR 0005).");
        Assert.Equal(Region, put.ScopeRegion);
    }
}
