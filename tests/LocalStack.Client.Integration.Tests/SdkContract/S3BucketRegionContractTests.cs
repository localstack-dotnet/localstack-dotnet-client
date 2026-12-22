using System.Threading;
using System.Threading.Tasks;
using Amazon.Runtime.Internal;
using Amazon.S3.Model;
using LocalStack.Client.Utils;

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>
/// Pins every AWS SDK internal the library's S3 bucket-region handler (<see cref="S3BucketRegion" />, ADR 0005) relies on:
/// each <c>AWSSDK.S3</c> member it reaches by name, the pipeline order it needs, the SDK rules it leans on, and the SDK defect
/// it works around. A failure names the internal that moved; until the handler follows it, the handler's failsafe falls
/// back to the AWS SDK's own behavior.
/// </summary>
/// <remarks>
/// <para>
/// The scheduled AWS SDK canary runs these tests on the floating <c>AwsSetupTrack=latest</c> Core and Setup. <c>AWSSDK.S3</c>
/// itself moves only when the catalog moves, so the catalog refresh must run them too.
/// </para>
/// <para>
/// Every request goes to a <see cref="RequestCapture" />, so nothing is sent; the environment is isolated by
/// <see cref="RegionTestEnvironment" />.
/// </para>
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class S3BucketRegionContractTests : IDisposable
{
    private const string Emulator = "http://s3-emulator:4566";
    private const string Region = "eu-central-1";
    private const string AmbientRegion = "eu-west-2";
    private const string Bucket = "contract-bucket";

    // Set only while a test probes the pipeline order, so the probe passes every other S3 request through.
    private static readonly AsyncLocal<OrderProbe?> ActiveProbe = new();

    private readonly RegionTestEnvironment _environment = new();

    static S3BucketRegionContractTests()
    {
        RuntimePipelineCustomizerRegistry.Instance.Register(new OrderProbeCustomizer());
    }

    public static TheoryData<string, string, string, bool> Members => new()
    {
        { "Amazon.S3.Model.PutBucketRequest", "UseClientRegion", "System.Boolean", false },
        { "Amazon.S3.Model.PutBucketRequest", "BucketRegion", "Amazon.S3.S3Region", false },
        { "Amazon.S3.Model.PutBucketRequest", "BucketRegionName", "System.String", true },
        { "Amazon.S3.Model.PutBucketRequest", "PutBucketConfiguration", "Amazon.S3.Model.PutBucketConfiguration", false },
        { "Amazon.S3.Model.PutBucketConfiguration", "Location", "Amazon.S3.Model.LocationInfo", false },
        { "Amazon.S3.Model.PutBucketConfiguration", "LocationConstraint", "Amazon.S3.BucketLocationConstraint", false },
        { "Amazon.S3.Model.DeleteBucketRequest", "UseClientRegion", "System.Boolean", true },
        { "Amazon.S3.Model.DeleteBucketRequest", "BucketRegion", "Amazon.S3.S3Region", false },
    };

    public void Dispose() => _environment.Dispose();

    [Fact]
    public void AmazonS3Client_Should_Keep_The_Type_Name_The_Customizer_Matches()
    {
        Assert.True(string.Equals("Amazon.S3.AmazonS3Client", typeof(AmazonS3Client).FullName, StringComparison.Ordinal) &&
                    string.Equals("AWSSDK.S3", typeof(AmazonS3Client).Assembly.GetName().Name, StringComparison.Ordinal),
            $"AWSSDK.S3 moved the S3 client type to {typeof(AmazonS3Client).AssemblyQualifiedName}; S3BucketRegion's customizer matches 'Amazon.S3.AmazonS3Client'.");
    }

    [Theory, MemberData(nameof(Members))]
    public void S3_Member_Should_Keep_The_Signature_The_Handler_Uses(string typeName, string member, string propertyType, bool writable)
    {
        System.Type? type = typeof(AmazonS3Client).Assembly.GetType(typeName);
        PropertyInfo? property = type?.GetProperty(member, BindingFlags.Public | BindingFlags.Instance);
        string expected = $"a public {propertyType} property with a getter{(writable ? " and a setter" : string.Empty)}";

        Assert.True(property is not null && string.Equals(propertyType, property.PropertyType.FullName, StringComparison.Ordinal) &&
                    property.GetMethod is { IsPublic: true } && (!writable || property.SetMethod is { IsPublic: true }),
            $"AWSSDK.S3 moved {typeName}.{member}: expected {expected}, found {Describe(property)}. S3BucketRegion falls back to the plain SDK until it follows.");
    }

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
    public async Task Outermost_Handler_Should_Run_Before_The_S3_PreMarshall_Handler_Async()
    {
        // With an ambient region, the SDK's pre-marshall handler sets BucketRegion; a handler added with AddHandler must see it unset.
        RegionTestEnvironment.SetAmbientRegion(AmbientRegion);
        using var capture = new RequestCapture();
        using AmazonS3Client s3 = CreatePlainClient();
        var request = new PutBucketRequest { BucketName = Bucket };
        var probe = new OrderProbe();
        ActiveProbe.Value = probe;
        try
        {
            await capture.CaptureAsync(() => s3.PutBucketAsync(request, TestContext.Current.CancellationToken));
        }
        finally
        {
            ActiveProbe.Value = null;
        }

        Assert.True(probe.Ran, "The AddHandler probe did not run for an S3 client.");
        Assert.True(probe.BucketRegionWasUnset && request.BucketRegion is not null,
            "RuntimePipeline.AddHandler no longer runs before AmazonS3PreMarshallHandler: S3BucketRegion's handler would see the SDK's region.");
    }

    [Fact]
    public async Task PreMarshall_Should_Keep_A_BucketRegionName_The_Request_Sets_Async()
    {
        RegionTestEnvironment.SetAmbientRegion(AmbientRegion);
        using var capture = new RequestCapture();
        using AmazonS3Client s3 = CreatePlainClient();

        CapturedRequest put = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket, BucketRegionName = Region },
            TestContext.Current.CancellationToken));

        Assert.True(put.LocationConstraints.Count == 1 && string.Equals(Region, put.LocationConstraints[0], StringComparison.Ordinal),
            $"AmazonS3PreMarshallHandler no longer leaves a set BucketRegionName alone: body constraints [{string.Join(", ", put.LocationConstraints)}].");
    }

    [Fact]
    public async Task DeleteBucket_Without_UseClientRegion_Should_Sign_With_AuthenticationRegion_Async()
    {
        RegionTestEnvironment.SetAmbientRegion(AmbientRegion);
        using var capture = new RequestCapture();
        using AmazonS3Client s3 = CreatePlainClient();

        CapturedRequest delete = await capture.CaptureAsync(() => s3.DeleteBucketAsync(new DeleteBucketRequest { BucketName = Bucket, UseClientRegion = false },
            TestContext.Current.CancellationToken));

        Assert.True(string.Equals(Region, delete.ScopeRegion, StringComparison.Ordinal),
            $"DeleteBucketRequest.UseClientRegion = false no longer signs with AuthenticationRegion: scope {delete.ScopeRegion}.");
    }

    [Fact]
    public async Task Sdk_Should_Still_Ignore_AuthenticationRegion_For_The_PutBucket_Region_Async()
    {
        // Removal condition (ADR 0005): remove the handler when https://github.com/aws/aws-sdk-net/issues/4608 is fixed in
        // the pinned SDK and this contract test fails.
        using var capture = new RequestCapture();
        using AmazonS3Client s3 = CreatePlainClient();

        CapturedRequest put = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));

        Assert.True(put.LocationConstraints.Count == 0,
            $"The AWS SDK now sends LocationConstraint [{string.Join(", ", put.LocationConstraints)}] with an explicit endpoint. " +
            "Remove S3BucketRegion if https://github.com/aws/aws-sdk-net/issues/4608 is fixed in the pinned SDK (ADR 0005).");
    }

    private static string Describe(PropertyInfo? property)
    {
        if (property is null)
        {
            return "no such property";
        }

        string getter = property.GetMethod is { IsPublic: true } ? "public getter" : "no public getter";
        string setter = property.SetMethod is { IsPublic: true } ? "public setter" : "no public setter";
        return $"{property.PropertyType.FullName} with {getter} and {setter}";
    }

    private AmazonS3Client CreatePlainClient() =>
        new(new BasicAWSCredentials("contract-id", "contract-secret"), new AmazonS3Config
        {
            ServiceURL = Emulator,
            AuthenticationRegion = Region,
            ForcePathStyle = true,
            Profile = _environment.EmptyProfile(),
        });

    /// <summary>Records whether the PutBucket request's <c>BucketRegion</c> was still unset when the outermost probe ran.</summary>
    private sealed class OrderProbe
    {
        public bool Ran { get; private set; }

        public bool BucketRegionWasUnset { get; private set; }

        public void Observe(object request)
        {
            Ran = true;
            BucketRegionWasUnset = request is PutBucketRequest { BucketRegion: null };
        }
    }

    private sealed class OrderProbeCustomizer : IRuntimePipelineCustomizer
    {
        public string UniqueName => "LocalStack.Client.Integration.Tests.S3BucketRegionOrderProbe";

        public void Customize(System.Type type, RuntimePipeline pipeline)
        {
            if (typeof(AmazonS3Client).IsAssignableFrom(type))
            {
                pipeline.AddHandler(new OrderProbeHandler());
            }
        }
    }

    private sealed class OrderProbeHandler : PipelineHandler
    {
        public override Task<T> InvokeAsync<T>(IExecutionContext executionContext)
        {
            ActiveProbe.Value?.Observe(executionContext.RequestContext.OriginalRequest);
            return base.InvokeAsync<T>(executionContext);
        }
    }
}
