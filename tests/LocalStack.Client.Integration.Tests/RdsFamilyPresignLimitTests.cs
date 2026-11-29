using Type = System.Type;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Amazon.Runtime.Internal;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// Pins known limit KL-6 (README, "Known issues"): with the <c>UseServiceUrl</c> setting, an RDS, Neptune or DocumentDB
/// operation that has <c>SourceRegion</c> set and <c>PreSignedUrl</c> null throws <see cref="NullReferenceException" /> in the
/// SDK's <c>PreSignedUrlRequestHandler</c>, because that handler reads <c>ClientConfig.RegionEndpoint.SystemName</c> and the
/// <c>ServiceURL</c> setter has cleared <c>RegionEndpoint</c>. An AWS-standard endpoint keeps <c>RegionEndpoint</c>, so the
/// control presigns for the emulator.
/// </summary>
/// <remarks>
/// <para>
/// Every request goes to a stub transport that records it and fails at once, so nothing is sent. The limit fails before
/// marshalling, so its transport sees no request. These clients accept <c>RegionEndpoint</c>, so the automatic service URL
/// (the data-plane detection) never applies to them.
/// </para>
/// <para>
/// If the SDK stops dereferencing <c>RegionEndpoint</c> there, the limit test fails: review KL-6 and its README entry. The
/// cases change process environment variables, so they run in the collection that never runs in parallel, and restore the
/// variables without reading their values.
/// </para>
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class RdsFamilyPresignLimitTests : IDisposable
{
    private const string EmulatorHost = "presign-emulator";
    private const int EmulatorPort = 4566;
    private const string Region = "eu-central-1";
    private const string SourceRegion = "us-west-2";

    private static readonly string[] TouchedVariables =
    [
        "AWS_ENDPOINT_URL", "AWS_ENDPOINT_URL_RDS", "AWS_ENDPOINT_URL_NEPTUNE", "AWS_ENDPOINT_URL_DOCDB", "AWS_IGNORE_CONFIGURED_ENDPOINT_URLS",
        "AWS_PROFILE", "AWS_CONFIG_FILE",
    ];

    // The README's KL-6 entry lists these; the inventory test keeps the list in step with the SDK.
    private static readonly string[] PresignedOperations =
    [
        "DocDB CopyDBClusterSnapshot", "DocDB CreateDBCluster", "Neptune CopyDBClusterSnapshot", "Neptune CreateDBCluster", "RDS CopyDBClusterSnapshot",
        "RDS CopyDBSnapshot", "RDS CreateDBCluster", "RDS CreateDBInstanceReadReplica", "RDS StartDBInstanceAutomatedBackupsReplication",
    ];

    // The temporary directory comes first, so a failure there cannot leave the variables cleared.
    private readonly TemporaryProfiles _profiles = new();
    private readonly ProcessEnvironmentScope _environment = new(TouchedVariables);

    public static TheoryData<string> Services => new() { "RDS", "Neptune", "DocDB" };

    public void Dispose()
    {
        _environment.Dispose();
        _profiles.Dispose();
    }

    [Fact]
    public void Presigned_Operations_Should_Be_The_Ones_Known_Limit_KL6_Lists()
    {
        var operations = new List<string>();
        foreach ((string service, Type marker) in new[]
                 {
                     ("RDS", typeof(Amazon.RDS.Internal.IPreSignedUrlRequest)), ("Neptune", typeof(Amazon.Neptune.Internal.IPreSignedUrlRequest)),
                     ("DocDB", typeof(Amazon.DocDB.Internal.IPreSignedUrlRequest)),
                 })
        {
            operations.AddRange(marker.Assembly.GetExportedTypes()
                                      .Where(type => type.IsClass && marker.IsAssignableFrom(type))
                                      .Select(type => $"{service} {type.Name.Substring(0, type.Name.Length - "Request".Length)}"));
        }

        Assert.Equal(PresignedOperations, operations.OrderBy(name => name, StringComparer.Ordinal), StringComparer.Ordinal);
    }

    [Theory, MemberData(nameof(Services))]
    public async Task Service_Url_Setting_Should_Hit_Known_Limit_KL6_In_The_Sdk_Presign_Handler_Async(string service)
    {
        using var culture = new CultureScope();
        using var transport = new RecordingHttpClientFactory();
        var config = new Config(new ConfigOptions(EmulatorHost, useSsl: false, useLegacyPorts: false, edgePort: EmulatorPort, useServiceUrl: true));
        PresignCase presign = PresignCase.Create(service, CreateSession(config), transport);
        using AmazonServiceClient client = presign.Client;

        Assert.Null(client.Config.RegionEndpoint);
        NullReferenceException failure = await Assert.ThrowsAsync<NullReferenceException>(presign.Call);

        Assert.Contains($"Amazon.{service}.Internal.PreSignedUrlRequestHandler", failure.StackTrace, StringComparison.Ordinal);
        Assert.Null(presign.PreSignedUrl());
        Assert.Equal(0, transport.Requests);
    }

    [Theory, MemberData(nameof(Services))]
    public async Task Aws_Standard_Endpoint_Should_Presign_For_The_Emulator_Async(string service)
    {
        using var culture = new CultureScope();
        string variable = service switch { "RDS" => "AWS_ENDPOINT_URL_RDS", "Neptune" => "AWS_ENDPOINT_URL_NEPTUNE", _ => "AWS_ENDPOINT_URL_DOCDB" };
        Environment.SetEnvironmentVariable(variable, $"http://{EmulatorHost}:{EmulatorPort}");
        FallbackInternalConfigurationFactory.Reset();
        using var transport = new RecordingHttpClientFactory();
        var config = new Config(new ConfigOptions("library-endpoint", useSsl: false, useLegacyPorts: false, edgePort: EmulatorPort));
        PresignCase presign = PresignCase.Create(service, CreateSession(config), transport);
        using AmazonServiceClient client = presign.Client;

        NotSupportedException reached = await Assert.ThrowsAsync<NotSupportedException>(presign.Call);

        Assert.Equal(StubHandler.ReachedMessage, reached.Message);
        Assert.Equal(1, transport.Requests);
        var presignedUrl = new Uri(presign.PreSignedUrl()!);
        Assert.Equal(EmulatorHost, presignedUrl.Host);
        Assert.Equal(EmulatorPort, presignedUrl.Port);
        Assert.Contains($"DestinationRegion={Region}", presignedUrl.Query, StringComparison.Ordinal);
        Assert.Contains($"%2F{SourceRegion}%2Frds%2Faws4_request", presignedUrl.Query, StringComparison.Ordinal);
    }

    private Session CreateSession(Config config) =>
        new(new SessionOptions("presign-id", "presign-secret", "presign-token", Region), config, new ProfileSessionReflection(_profiles.Write(string.Empty)));

    /// <summary>One cross-region operation of a service: the client, the call, and the request's <c>PreSignedUrl</c> afterwards.</summary>
    private sealed record PresignCase(AmazonServiceClient Client, Func<Task> Call, Func<string?> PreSignedUrl)
    {
        public static PresignCase Create(string service, Session session, HttpClientFactory transport)
        {
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            PresignCase presign;
            switch (service)
            {
                case "RDS":
                {
                    var client = (AmazonRDSClient)session.CreateClientByInterface<IAmazonRDS>();
                    var request = new Amazon.RDS.Model.CopyDBSnapshotRequest
                    {
                        SourceDBSnapshotIdentifier = $"arn:aws:rds:{SourceRegion}:000000000000:snapshot:source", TargetDBSnapshotIdentifier = "target",
                        SourceRegion = SourceRegion,
                    };
                    presign = new PresignCase(client, () => client.CopyDBSnapshotAsync(request, cancellationToken), () => request.PreSignedUrl);
                    break;
                }
                case "Neptune":
                {
                    var client = (AmazonNeptuneClient)session.CreateClientByInterface<IAmazonNeptune>();
                    var request = new Amazon.Neptune.Model.CopyDBClusterSnapshotRequest
                    {
                        SourceDBClusterSnapshotIdentifier = $"arn:aws:rds:{SourceRegion}:000000000000:cluster-snapshot:source",
                        TargetDBClusterSnapshotIdentifier = "target", SourceRegion = SourceRegion,
                    };
                    presign = new PresignCase(client, () => client.CopyDBClusterSnapshotAsync(request, cancellationToken), () => request.PreSignedUrl);
                    break;
                }
                default:
                {
                    var client = (AmazonDocDBClient)session.CreateClientByInterface<IAmazonDocDB>();
                    var request = new Amazon.DocDB.Model.CopyDBClusterSnapshotRequest
                    {
                        SourceDBClusterSnapshotIdentifier = $"arn:aws:rds:{SourceRegion}:000000000000:cluster-snapshot:source",
                        TargetDBClusterSnapshotIdentifier = "target", SourceRegion = SourceRegion,
                    };
                    presign = new PresignCase(client, () => client.CopyDBClusterSnapshotAsync(request, cancellationToken), () => request.PreSignedUrl);
                    break;
                }
            }

            ((ClientConfig)presign.Client.Config).HttpClientFactory = transport;
            return presign;
        }
    }

    private sealed class RecordingHttpClientFactory : HttpClientFactory, IDisposable
    {
        private readonly StubHandler _handler = new();

        public int Requests => _handler.Requests;

        public override HttpClient CreateHttpClient(IClientConfig clientConfig) => new(_handler, disposeHandler: false);

        public override bool UseSDKHttpClientCaching(IClientConfig clientConfig) => false;

        public override bool DisposeHttpClientsAfterUse(IClientConfig clientConfig) => true;

        public void Dispose() => _handler.Dispose();
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public const string ReachedMessage = "The request reached the stub transport.";

        private int _requests;

        public int Requests => Volatile.Read(ref _requests);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requests);
            throw new NotSupportedException(ReachedMessage);
        }
    }
}
