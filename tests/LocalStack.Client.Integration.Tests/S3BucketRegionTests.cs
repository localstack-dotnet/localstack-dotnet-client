using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Trace = System.Diagnostics.Trace;
using System.Threading;
using System.Threading.Tasks;
using Amazon.S3.Model;
using LocalStack.Client.Integration.Tests.SdkContract;
using LocalStack.Client.Utils;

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
    private const string HandlerWarning = "LocalStack.Client: AWSSDK.S3 no longer has PutBucketRequest";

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
            BucketName = Bucket,
            PutBucketConfiguration = new PutBucketConfiguration { LocationConstraint = Amazon.S3.BucketLocationConstraint.FindValue("sa-east-1") },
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

    public static TheoryData<string> OptOuts => new() { "BucketRegion", "BucketRegionName", "UseClientRegion", "Location", "LocationConstraint" };

    [Theory, MemberData(nameof(OptOuts))]
    public async Task PutBucket_Should_Not_Write_A_Region_When_The_Request_Opts_Out_Async(string optOut)
    {
        // The body cannot show every opt-out (the marshaller prefers BucketRegion over BucketRegionName), so a spy on the
        // shipped members seam shows whether the handler wrote a region at all.
        using var capture = new RequestCapture();
        IS3BucketRequestMembers shipped = S3BucketRegion.Members;
        var spy = new SpyMembers(shipped);
        S3BucketRegion.Members = spy;
        try
        {
            using AmazonS3Client s3 = CreateLibraryClient(Mode.ServiceUrlSetting, Region);
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;

            await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, cancellationToken));
            Assert.True(spy.RegionNameWrites > 0, "The spy saw no write for a request that leaves the region to the client.");
            spy.Reset();

            await capture.CaptureAsync(() => s3.PutBucketAsync(OptedOut(optOut), cancellationToken));
            Assert.Equal(0, spy.RegionNameWrites);
        }
        finally
        {
            S3BucketRegion.Members = shipped;
        }
    }

    [Theory, MemberData(nameof(OptOuts))]
    public void Shipped_Members_Should_Report_Each_Opt_Out(string optOut)
    {
        // The members this TFM ships: UnsafeAccessor on net10+, reflection on net472.
        IS3BucketRequestMembers members = S3BucketRegion.Members;

        Assert.True(members.TryGetPutBucket(OptedOut(optOut), out bool useClientRegion, out _, out bool regionChosen));
        Assert.True(!useClientRegion || regionChosen, $"The {optOut} opt-out was not reported.");
    }

    [Fact]
    public async Task Bucket_Requests_Should_Be_Unchanged_After_The_Call_Async()
    {
        using var capture = new RequestCapture();
        using AmazonS3Client s3 = CreateLibraryClient(Mode.ServiceUrlSetting, Region);
        var put = new PutBucketRequest { BucketName = Bucket };
        var delete = new DeleteBucketRequest { BucketName = Bucket };

        await capture.CaptureAsync(() => s3.PutBucketAsync(put, TestContext.Current.CancellationToken));
        await capture.CaptureAsync(() => s3.DeleteBucketAsync(delete, TestContext.Current.CancellationToken));

        Assert.True(string.IsNullOrEmpty(put.BucketRegionName));
        Assert.True(put.UseClientRegion);
        Assert.True(delete.UseClientRegion);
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
            ServiceURL = Emulator,
            AuthenticationRegion = Region,
            ForcePathStyle = true,
            Profile = _environment.EmptyProfile(),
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
            ServiceURL = Emulator,
            AuthenticationRegion = Region,
            ForcePathStyle = true,
            Profile = _environment.EmptyProfile(),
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

    [Fact]
    public async Task Handler_Should_Fall_Back_To_The_Sdk_And_Warn_Once_When_A_Member_Is_Missing_Async()
    {
        // The seam resolves every AWSSDK.S3 member to "not found", as a changed SDK would.
        using var capture = new RequestCapture();
        using var warnings = new RecordingTraceListener();
        IS3BucketRequestMembers members = S3BucketRegion.Members;
        S3BucketRegion.Members = new MissingMembers();
        Trace.Listeners.Add(warnings);
        try
        {
            using AmazonS3Client s3 = CreateLibraryClient(Mode.ServiceUrlSetting, Region);
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;

            CapturedRequest first = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, cancellationToken));
            CapturedRequest second = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, cancellationToken));
            await capture.CaptureAsync(() => s3.DeleteBucketAsync(new DeleteBucketRequest { BucketName = Bucket }, cancellationToken));

            // The AWS SDK's own choice with no ambient region: no constraint, as Plain_Sdk_Client_Should_Keep_The_Sdk_Behavior_Async shows.
            Assert.Empty(first.LocationConstraints);
            Assert.Empty(second.LocationConstraints);
            Assert.Single(warnings.Lines, line => IsHandlerWarning(line));
        }
        finally
        {
            Trace.Listeners.Remove(warnings);
            S3BucketRegion.Members = members;
            S3BucketRegion.ResetFailsafe();
        }
    }


    [Fact]
    public async Task Handler_Should_Disarm_And_Continue_When_The_Trace_Listener_Throws_Async()
    {
        using var capture = new RequestCapture();
        using AmazonS3Client s3 = CreateLibraryClient(Mode.ServiceUrlSetting, Region);
        using var warnings = new ThrowingTraceListener();
        IS3BucketRequestMembers members = S3BucketRegion.Members;
        S3BucketRegion.Members = new MissingMembers();
        Trace.Listeners.Add(warnings);
        try
        {
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            CapturedRequest first = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, cancellationToken));

            S3BucketRegion.Members = members;
            CapturedRequest second = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, cancellationToken));

            Assert.Empty(first.LocationConstraints);
            Assert.Empty(second.LocationConstraints);
            Assert.Equal(1, warnings.Attempts);
        }
        finally
        {
            Trace.Listeners.Remove(warnings);
            S3BucketRegion.Members = members;
            S3BucketRegion.ResetFailsafe();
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

#if NETFRAMEWORK
    [Fact]
    public void Reflection_Members_Should_Report_Not_Found_Instead_Of_Throwing()
    {
        // The reflection path ships in the netstandard2.0 and net472 assets, so this test runs only on net472.
        var members = new S3BucketRequestReflection();

        Assert.False(members.TryGetPutBucket(new AmbiguousPutBucketRequest(), out _, out _, out _));
        Assert.False(members.TryGetPutBucket(new ThrowingPutBucketRequest(), out _, out _, out _));
        Assert.False(members.TrySetPutBucketRegionName(new ThrowingPutBucketRequest(), Region));
        Assert.False(members.TryGetDeleteBucket(new AmbiguousDeleteBucketRequest(), out _, out _));
        Assert.False(members.TrySetDeleteBucketUseClientRegion(new AmbiguousDeleteBucketRequest(), value: false));
        // The same instance still resolves the real requests: a failed lookup is not cached for another expected shape.
        Assert.True(members.TryGetPutBucket(new PutBucketRequest { BucketName = Bucket }, out bool useClientRegion, out _, out bool regionChosen));
        Assert.True(useClientRegion);
        Assert.False(regionChosen);
    }

    [Fact]
    public async Task Reflection_Handler_Should_Fall_Back_To_The_Sdk_And_Warn_Once_When_A_Member_Is_Ambiguous_Async()
    {
        using var capture = new RequestCapture();
        using var warnings = new RecordingTraceListener();
        Trace.Listeners.Add(warnings);
        try
        {
            using AmazonS3Client s3 = CreateLibraryClient(Mode.ServiceUrlSetting, Region);
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;

            CapturedRequest first = await capture.CaptureAsync(() => s3.PutBucketAsync(new AmbiguousPutBucketRequest { BucketName = Bucket }, cancellationToken));
            CapturedRequest second = await capture.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, cancellationToken));

            // Disarmed for the process: the SDK's own choice with no ambient region, no constraint, for both requests.
            Assert.Empty(first.LocationConstraints);
            Assert.Empty(second.LocationConstraints);
            Assert.Single(warnings.Lines, line => IsHandlerWarning(line));
        }
        finally
        {
            Trace.Listeners.Remove(warnings);
            S3BucketRegion.ResetFailsafe();
        }
    }

    /// <summary>Hides <c>UseClientRegion</c> with another type, so the reflection lookup is ambiguous.</summary>
    internal sealed class AmbiguousPutBucketRequest : PutBucketRequest
    {
        public new string? UseClientRegion { get; set; }
    }

    /// <summary>A <c>UseClientRegion</c> getter and a <c>BucketRegionName</c> setter that throw.</summary>
    internal sealed class ThrowingPutBucketRequest : PutBucketRequest
    {
        public new bool UseClientRegion => throw new NotSupportedException("A changed SDK getter.");

        public new string? BucketRegionName
        {
            get => null;
            set => throw new NotSupportedException("A changed SDK setter.");
        }
    }

    /// <summary>Hides <c>UseClientRegion</c> with another type, so the reflection lookup is ambiguous.</summary>
    internal sealed class AmbiguousDeleteBucketRequest : DeleteBucketRequest
    {
        public new string? UseClientRegion { get; set; }
    }

#endif
    private static bool IsHandlerWarning(string line) =>
#if NETFRAMEWORK
        line.IndexOf(HandlerWarning, StringComparison.Ordinal) >= 0;
#else
        line.Contains(HandlerWarning, StringComparison.Ordinal);
#endif

    private static PutBucketRequest OptedOut(string optOut) => optOut switch
    {
        "BucketRegion" => new PutBucketRequest { BucketName = Bucket, BucketRegion = Amazon.S3.S3Region.USWest1 },
        "BucketRegionName" => new PutBucketRequest { BucketName = Bucket, BucketRegionName = "us-west-2" },
        "UseClientRegion" => new PutBucketRequest { BucketName = Bucket, UseClientRegion = false },
        "Location" => new PutBucketRequest
        {
            BucketName = Bucket,
            PutBucketConfiguration = new PutBucketConfiguration
            {
                Location = new Amazon.S3.Model.LocationInfo { Name = "usw2-az1", Type = Amazon.S3.LocationType.AvailabilityZone },
            },
        },
        _ => new PutBucketRequest
        {
            BucketName = Bucket,
            PutBucketConfiguration = new PutBucketConfiguration { LocationConstraint = Amazon.S3.BucketLocationConstraint.FindValue("sa-east-1") },
        },
    };

    /// <summary>Delegates to the shipped members and counts the handler's <c>BucketRegionName</c> writes, not its restores.</summary>
    private sealed class SpyMembers : IS3BucketRequestMembers
    {
        private readonly IS3BucketRequestMembers _inner;
        private int _regionNameWrites;

        public SpyMembers(IS3BucketRequestMembers inner)
        {
            _inner = inner;
        }

        public int RegionNameWrites => Volatile.Read(ref _regionNameWrites);

        public void Reset() => Volatile.Write(ref _regionNameWrites, 0);

        public bool TryGetPutBucket(object request, out bool useClientRegion, out string? bucketRegionName, out bool regionChosen) =>
            _inner.TryGetPutBucket(request, out useClientRegion, out bucketRegionName, out regionChosen);

        public bool TrySetPutBucketRegionName(object request, string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                Interlocked.Increment(ref _regionNameWrites);
            }

            return _inner.TrySetPutBucketRegionName(request, value);
        }

        public bool TryGetDeleteBucket(object request, out bool useClientRegion, out bool regionChosen) =>
            _inner.TryGetDeleteBucket(request, out useClientRegion, out regionChosen);

        public bool TrySetDeleteBucketUseClientRegion(object request, bool value) => _inner.TrySetDeleteBucketUseClientRegion(request, value);
    }

    /// <summary>A members seam that finds none of the AWSSDK.S3 members.</summary>
    private sealed class MissingMembers : IS3BucketRequestMembers
    {
        public bool TryGetPutBucket(object request, out bool useClientRegion, out string? bucketRegionName, out bool regionChosen)
        {
            (useClientRegion, bucketRegionName, regionChosen) = (false, null, false);
            return false;
        }

        public bool TrySetPutBucketRegionName(object request, string? value) => false;

        public bool TryGetDeleteBucket(object request, out bool useClientRegion, out bool regionChosen)
        {
            (useClientRegion, regionChosen) = (false, false);
            return false;
        }

        public bool TrySetDeleteBucketUseClientRegion(object request, bool value) => false;
    }

    private sealed class ThrowingTraceListener : TraceListener
    {
        public int Attempts { get; private set; }

        public override void Write(string? message) => WriteLine(message);

        public override void WriteLine(string? message)
        {
            if (message is not null && IsHandlerWarning(message))
            {
                Attempts++;
                throw new IOException("The trace listener could not write the warning.");
            }
        }
    }

    /// <summary>Records every line written to <see cref="Trace" /> while it is registered.</summary>
    private sealed class RecordingTraceListener : TraceListener
    {
        private readonly List<string> _lines = [];

        public IReadOnlyList<string> Lines
        {
            get
            {
                lock (_lines)
                {
                    return [.. _lines];
                }
            }
        }

        public override void Write(string? message) => WriteLine(message);

        public override void WriteLine(string? message)
        {
            lock (_lines)
            {
                _lines.Add(message ?? string.Empty);
            }
        }
    }
}
