using System.Collections.Generic;
using System.Diagnostics;
using Trace = System.Diagnostics.Trace;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Amazon.Runtime.Internal;
using Amazon.S3.Model;
using LocalStack.Client.Integration.Tests.SdkContract;
using LocalStack.Client.Utils;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// Pins the S3 bucket region of the clients the library builds (EP-9, SR-6): with an explicit endpoint, PutBucket without a
/// region of its own creates the bucket in the library's region, and DeleteBucket signs with it, whatever the ambient
/// <c>AWS_REGION</c>; a choice the request makes itself is kept, and the plain AWS SDK client is untouched.
/// </summary>
/// <remarks>
/// Every request goes to a stub transport that records the URL, the body and the credential scope, then fails, so nothing
/// is sent. The cases set process environment variables, including a temporary empty shared config and credentials file and
/// <c>AWS_EC2_METADATA_DISABLED</c>, so they run in the collection that never runs in parallel and restore every variable without reading its value.
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class S3BucketRegionTests : IDisposable
{
    private const string Emulator = "http://s3-emulator:4566";
    private const string Region = "eu-central-1";
    private const string AmbientRegion = "eu-west-2";
    private const string Bucket = "region-bucket";

    private static readonly string[] TouchedVariables =
    [
        "AWS_ENDPOINT_URL", "AWS_ENDPOINT_URL_S3", "AWS_IGNORE_CONFIGURED_ENDPOINT_URLS", "AWS_REGION", "AWS_DEFAULT_REGION", "AWS_PROFILE",
        "AWS_CONFIG_FILE", "AWS_SHARED_CREDENTIALS_FILE", "AWS_EC2_METADATA_DISABLED",
    ];

    private readonly TemporaryProfiles _profiles = new();
    private readonly ProcessEnvironmentScope _environment = new(TouchedVariables);
    private readonly CultureScope _culture = new();
    private readonly string _emptyFiles = Path.Combine(Path.GetTempPath(), "localstack-s3-region-" + Guid.NewGuid().ToString("N"));

    public S3BucketRegionTests()
    {
        // The SDK's region fallback reads the shared files; empty ones keep the user's own region out of every case.
        Directory.CreateDirectory(_emptyFiles);
        File.WriteAllText(Path.Combine(_emptyFiles, "config"), string.Empty);
        File.WriteAllText(Path.Combine(_emptyFiles, "credentials"), string.Empty);
        Environment.SetEnvironmentVariable("AWS_CONFIG_FILE", Path.Combine(_emptyFiles, "config"));
        Environment.SetEnvironmentVariable("AWS_SHARED_CREDENTIALS_FILE", Path.Combine(_emptyFiles, "credentials"));
        // Without a region, the SDK's fallback would otherwise ask the EC2 instance metadata endpoint.
        Environment.SetEnvironmentVariable("AWS_EC2_METADATA_DISABLED", "true");
        ResetSdkCaches();
    }

    public static TheoryData<string, bool> ExplicitModes => new()
    {
        { Mode.ServiceUrlSetting, false }, { Mode.ServiceUrlSetting, true }, { Mode.AwsStandardEndpoint, false }, { Mode.AwsStandardEndpoint, true },
    };

    public void Dispose()
    {
        _culture.Dispose();
        _environment.Dispose();
        ResetSdkCaches();
        _profiles.Dispose();
        Directory.Delete(_emptyFiles, recursive: true);
    }

    [Theory, MemberData(nameof(ExplicitModes))]
    public async Task PutBucket_Should_Create_The_Bucket_In_The_Library_Region_With_An_Explicit_Endpoint_Async(string mode, bool ambientRegion)
    {
        SetAmbientRegion(ambientRegion ? AmbientRegion : null);
        using var transport = new CapturingHttpClientFactory();
        using AmazonS3Client s3 = CreateLibraryClient(mode, Region, transport);

        Captured put = await transport.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));

        Assert.Equal([Region], put.LocationConstraints);
        Assert.Equal(Region, put.ScopeRegion);
    }

    [Theory, MemberData(nameof(ExplicitModes))]
    public async Task DeleteBucket_Should_Sign_With_The_Library_Region_With_An_Explicit_Endpoint_Async(string mode, bool ambientRegion)
    {
        SetAmbientRegion(ambientRegion ? AmbientRegion : null);
        using var transport = new CapturingHttpClientFactory();
        using AmazonS3Client s3 = CreateLibraryClient(mode, Region, transport);

        Captured delete = await transport.CaptureAsync(() => s3.DeleteBucketAsync(new DeleteBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));

        Assert.Equal(Region, delete.ScopeRegion);
    }

    [Theory]
    [InlineData("us-east-1", null)]
    [InlineData("eu-west-1", "EU")]
    [InlineData("ap-southeast-2", "ap-southeast-2")]
    public async Task PutBucket_Should_Map_The_Library_Region_As_The_Sdk_Does_Async(string region, string? constraint)
    {
        using var transport = new CapturingHttpClientFactory();
        using AmazonS3Client s3 = CreateLibraryClient(Mode.ServiceUrlSetting, region, transport);

        Captured put = await transport.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));

        Assert.Equal(constraint is null ? [] : [constraint], put.LocationConstraints);
        Assert.Equal(region, put.ScopeRegion);
    }

    [Fact]
    public async Task PutBucket_Should_Keep_A_Region_The_Request_Chooses_Async()
    {
        using var transport = new CapturingHttpClientFactory();
        using AmazonS3Client s3 = CreateLibraryClient(Mode.ServiceUrlSetting, Region, transport);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        Captured named = await transport.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket, BucketRegionName = "us-west-2" }, cancellationToken));
        Captured optedOut = await transport.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket, UseClientRegion = false }, cancellationToken));
        Captured configured = await transport.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest
        {
            BucketName = Bucket, PutBucketConfiguration = new PutBucketConfiguration { LocationConstraint = Amazon.S3.BucketLocationConstraint.FindValue("sa-east-1") },
        }, cancellationToken));

        Assert.Equal(["us-west-2"], named.LocationConstraints);
        Assert.Empty(optedOut.LocationConstraints);
        Assert.Equal(["sa-east-1"], configured.LocationConstraints);
    }

    [Fact]
    public async Task Bucket_Requests_Should_Be_Unchanged_After_The_Call_Async()
    {
        using var transport = new CapturingHttpClientFactory();
        using AmazonS3Client s3 = CreateLibraryClient(Mode.ServiceUrlSetting, Region, transport);
        var put = new PutBucketRequest { BucketName = Bucket };
        var delete = new DeleteBucketRequest { BucketName = Bucket };

        await transport.CaptureAsync(() => s3.PutBucketAsync(put, TestContext.Current.CancellationToken));
        await transport.CaptureAsync(() => s3.DeleteBucketAsync(delete, TestContext.Current.CancellationToken));

        Assert.True(string.IsNullOrEmpty(put.BucketRegionName));
        Assert.True(put.UseClientRegion);
        Assert.True(delete.UseClientRegion);
    }

    [Fact]
    public async Task Proxy_Mode_Should_Keep_The_Sdk_Region_From_RegionEndpoint_Async()
    {
        SetAmbientRegion(AmbientRegion);
        using var transport = new CapturingHttpClientFactory();
        using AmazonS3Client s3 = CreateLibraryClient(Mode.Proxy, Region, transport);

        Captured put = await transport.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));
        Captured delete = await transport.CaptureAsync(() => s3.DeleteBucketAsync(new DeleteBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));

        Assert.Equal([Region], put.LocationConstraints);
        Assert.Equal(Region, put.ScopeRegion);
        Assert.Equal(Region, delete.ScopeRegion);
    }

    [Fact]
    public async Task Plain_Sdk_Client_Should_Keep_The_Sdk_Behavior_Async()
    {
        using var transport = new CapturingHttpClientFactory();
        // A library client first, so that whatever the library registers process-wide is in place.
        using AmazonS3Client library = CreateLibraryClient(Mode.ServiceUrlSetting, Region, transport);
        using var plain = new AmazonS3Client(new BasicAWSCredentials("plain-id", "plain-secret"), new AmazonS3Config
        {
            ServiceURL = Emulator, AuthenticationRegion = Region, ForcePathStyle = true, HttpClientFactory = transport, Profile = _profiles.Write(string.Empty),
        });

        Captured put = await transport.CaptureAsync(() => plain.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, TestContext.Current.CancellationToken));

        // The SDK reads the bucket region from the endpoint URL, then the (empty) ambient region: no constraint.
        Assert.Empty(put.LocationConstraints);
        Assert.Equal(Region, put.ScopeRegion);
    }

    [Theory]
    [InlineData(Region, Region)]
    [InlineData(null, "us-east-1")]
    [InlineData("us-east-1", "us-east-1")]
    public async Task Identical_Settings_Should_Send_What_The_Plain_Sdk_Sends_Async(string? ambientRegion, string libraryRegion)
    {
        // Rows (a), (b) and (c): AWS_ENDPOINT_URL_S3 names the emulator and the library's region equals the ambient one, if any.
        SetAmbientRegion(ambientRegion);
        Environment.SetEnvironmentVariable("AWS_ENDPOINT_URL_S3", Emulator);
        ResetSdkCaches();
        using var transport = new CapturingHttpClientFactory();
        using AmazonS3Client library = CreateLibraryClient(Mode.Proxy, libraryRegion, transport);
        using var plain = new AmazonS3Client(new BasicAWSCredentials("plain-id", "plain-secret"),
            new AmazonS3Config { ForcePathStyle = true, HttpClientFactory = transport, Profile = _profiles.Write(string.Empty) });
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        foreach (Func<IAmazonS3, Task> call in new Func<IAmazonS3, Task>[]
                 {
                     s3 => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, cancellationToken),
                     s3 => s3.DeleteBucketAsync(new DeleteBucketRequest { BucketName = Bucket }, cancellationToken),
                 })
        {
            Captured fromLibrary = await transport.CaptureAsync(() => call(library));
            Captured fromPlain = await transport.CaptureAsync(() => call(plain));

            Assert.Equal(fromPlain.Url, fromLibrary.Url);
            Assert.Equal(fromPlain.LocationConstraints, fromLibrary.LocationConstraints);
            Assert.Equal(fromPlain.ScopeRegion, fromLibrary.ScopeRegion);
        }
    }

    [Fact]
    public async Task Handler_Should_Fall_Back_To_The_Sdk_And_Warn_Once_When_A_Member_Is_Missing_Async()
    {
        // The seam resolves every AWSSDK.S3 member to "not found", as a changed SDK would.
        using var transport = new CapturingHttpClientFactory();
        using var warnings = new RecordingTraceListener();
        IS3BucketRequestMembers members = S3BucketRegion.Members;
        S3BucketRegion.Members = new MissingMembers();
        Trace.Listeners.Add(warnings);
        try
        {
            using AmazonS3Client s3 = CreateLibraryClient(Mode.ServiceUrlSetting, Region, transport);
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;

            Captured first = await transport.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, cancellationToken));
            Captured second = await transport.CaptureAsync(() => s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket }, cancellationToken));
            await transport.CaptureAsync(() => s3.DeleteBucketAsync(new DeleteBucketRequest { BucketName = Bucket }, cancellationToken));

            // The AWS SDK's own choice with no ambient region: no constraint, as Plain_Sdk_Client_Should_Keep_The_Sdk_Behavior_Async shows.
            Assert.Empty(first.LocationConstraints);
            Assert.Empty(second.LocationConstraints);
            Assert.Single(warnings.Lines, line => line.Contains("LocalStack.Client: AWSSDK.S3 no longer has PutBucketRequest", StringComparison.Ordinal));
        }
        finally
        {
            Trace.Listeners.Remove(warnings);
            S3BucketRegion.Members = members;
            S3BucketRegion.ResetFailsafe();
        }
    }

    private static void SetAmbientRegion(string? region)
    {
        Environment.SetEnvironmentVariable("AWS_REGION", region);
        ResetSdkCaches();
    }

    private static void ResetSdkCaches()
    {
        FallbackRegionFactory.Reset();
        FallbackInternalConfigurationFactory.Reset();
    }

    private AmazonS3Client CreateLibraryClient(string mode, string region, HttpClientFactory transport)
    {
        if (string.Equals(mode, Mode.AwsStandardEndpoint, StringComparison.Ordinal))
        {
            Environment.SetEnvironmentVariable("AWS_ENDPOINT_URL_S3", Emulator);
            ResetSdkCaches();
        }

        string host = string.Equals(mode, Mode.AwsStandardEndpoint, StringComparison.Ordinal) ? "library-endpoint" : "s3-emulator";
        var config = new Config(new ConfigOptions(host, useSsl: false, useLegacyPorts: false, edgePort: 4566, useServiceUrl: string.Equals(mode, Mode.ServiceUrlSetting, StringComparison.Ordinal)));
        var session = new Session(new SessionOptions("region-id", "region-secret", "region-token", region), config,
            new ProfileSessionReflection(_profiles.Write(string.Empty)));
        var client = (AmazonS3Client)session.CreateClientByInterface<IAmazonS3>();
        ((ClientConfig)client.Config).HttpClientFactory = transport;

        return client;
    }

    /// <summary>How the library client gets its endpoint; theory data names them as strings.</summary>
    private static class Mode
    {
        public const string Proxy = "proxy";
        public const string ServiceUrlSetting = "service-url-setting";
        public const string AwsStandardEndpoint = "aws-standard-endpoint";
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

    /// <summary>What the stub transport saw of one request.</summary>
    private sealed record Captured(string Url, IReadOnlyList<string> LocationConstraints, string? ScopeRegion);

    /// <summary>A transport that records one request at a time and fails it, so nothing is sent.</summary>
    private sealed class CapturingHttpClientFactory : HttpClientFactory, IDisposable
    {
        private readonly CapturingHandler _handler = new();

        public override HttpClient CreateHttpClient(IClientConfig clientConfig) => new(_handler, disposeHandler: false);

        public override bool UseSDKHttpClientCaching(IClientConfig clientConfig) => false;

        public override bool DisposeHttpClientsAfterUse(IClientConfig clientConfig) => true;

        public void Dispose() => _handler.Dispose();

        public async Task<Captured> CaptureAsync(Func<Task> call)
        {
            _handler.Clear();
            NotSupportedException stopped = await Assert.ThrowsAsync<NotSupportedException>(call).ConfigureAwait(false);
            Assert.Equal(CapturingHandler.StoppedMessage, stopped.Message);

            return _handler.Take();
        }

        private sealed class CapturingHandler : HttpMessageHandler
        {
            public const string StoppedMessage = "Captured by the stub transport.";

            private Captured? _last;

            public void Clear() => _last = null;

            public Captured Take() => _last ?? throw new InvalidOperationException("The stub transport saw no request.");

            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
#if NETFRAMEWORK
                string body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
#else
                string body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
#endif
                // The SDK adds the header without validation, so the typed Authorization property can stay empty.
                string authorization = request.Headers.TryGetValues("Authorization", out IEnumerable<string>? values) ? string.Join(",", values) : string.Empty;
                Match scope = CredentialScope.Match(authorization);
                _last = new Captured(request.RequestUri!.AbsoluteUri, LocationConstraint.Matches(body).Cast<Match>().Select(match => match.Groups["value"].Value).ToList(),
                    scope.Success ? scope.Groups["region"].Value : null);

                throw new NotSupportedException(StoppedMessage);
            }

            private static readonly Regex LocationConstraint = new("<LocationConstraint>(?<value>[^<]*)</LocationConstraint>", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));

            private static readonly Regex CredentialScope = new("Credential=[^/]+/[0-9]{8}/(?<region>[^/]+)/s3/aws4_request", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));
        }
    }
}
