using System.Collections.Generic;
using Amazon.IotData.Model;
using Amazon.Runtime.Endpoints;
using Amazon.S3.Model;
using LocalStack.Client.Exceptions;
using LocalStack.Client.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>
/// Pins the AWS SDK contract "read order and endpoint preservation", and that every library creation path keeps an
/// AWS-standard endpoint through the client constructor.
/// </summary>
/// <remarks>
/// <para>
/// The SDK resolves <c>AWS_ENDPOINT_URL*</c> or a profile <c>endpoint_url</c> lazily, at the first <c>ServiceURL</c> read, and
/// only once. On a fresh configuration with no explicit region, reading <c>ServiceURL</c> before the constructor resolves the
/// endpoint, and the constructor's region probe then sets <c>RegionEndpoint</c>, whose setter clears it again (row B).
/// <c>Session.ApplyEndpoint</c> depends on the safe order: it sets <c>RegionEndpoint</c> first, or with a blank
/// <c>RegionName</c> sets <c>ServiceURL = null</c>, which stops the probe, and only then reads <c>ServiceURL</c>. The plain-SDK
/// rows tell us when the SDK changes; the library rows assert the endpoint each creation path's client resolves for a request.
/// </para>
/// <para>
/// Nothing is sent: the endpoint comes from <c>DetermineServiceOperationEndpoint</c>. The cases set process variables and the
/// default profile through <see cref="RegionTestEnvironment" />, so they run in the collection that never runs in parallel.
/// </para>
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class EndpointReadOrderContractTests : IDisposable
{
    private const string StandardEndpoint = "http://standard-emulator:4566";
    private const string StandardHost = "standard-emulator";
    private const string Bucket = "probe-bucket";
    private const string LibraryHttpsEndpoint = "https://library-endpoint:4566";

    // Type values, not literals, so the calls exercise the Type overloads the generic ones would bypass.
    private static readonly System.Type S3Interface = typeof(IAmazonS3);
    private static readonly System.Type S3Implementation = typeof(AmazonS3Client);
    private static readonly System.Type IotDataInterface = typeof(IAmazonIotData);
    private static readonly System.Type FallbackClientType = typeof(FallbackClient);

    private readonly RegionTestEnvironment _environment = new();

    public static TheoryData<string> Sources => new() { Source.Variable, Source.Profile };

    public static TheoryData<string, string, bool, bool> LibraryRows
    {
        get
        {
            var rows = new TheoryData<string, string, bool, bool>();
            foreach (string path in new[] { Path.StaticFactory, Path.InterfaceType, Path.ImplementationGeneric, Path.ImplementationType, Path.DependencyInjection })
            {
                foreach (string source in new[] { Source.Variable, Source.Profile })
                {
                    rows.Add(path, source, false, false);
                    rows.Add(path, source, true, false);
                    rows.Add(path, source, true, true);
                }
            }

            return rows;
        }
    }

    public void Dispose() => _environment.Dispose();

    public static TheoryData<string, bool, bool, bool> HttpsRows
    {
        get
        {
            var rows = new TheoryData<string, bool, bool, bool>();
            foreach (string path in new[] { Path.StaticFactory, Path.InterfaceType, Path.ImplementationGeneric, Path.ImplementationType, Path.DependencyInjection, Path.ReflectionFallback })
            {
                rows.Add(path, false, false, false);
                rows.Add(path, true, false, false);
                rows.Add(path, true, false, true);
                rows.Add(path, false, true, false);
                rows.Add(path, true, true, true);
            }

            return rows;
        }
    }

    [Theory, MemberData(nameof(HttpsRows))]
    public void UseSsl_Should_Resolve_An_Explicit_Endpoint_On_Every_Creation_Path(string path, bool serviceUrlSetting, bool standardEndpoint, bool blankRegion)
    {
        RegionTestEnvironment.SetAmbientRegion("us-west-2");
        RegionTestEnvironment.Set("AWS_USE_FIPS_ENDPOINT", "true");
        RegionTestEnvironment.Set("AWS_USE_DUALSTACK_ENDPOINT", "true");
        if (standardEndpoint)
        {
            UseStandardEndpoint(Source.Variable, ambientRegion: false);
        }

        string? region = blankRegion ? null : "eu-central-1";
        using AmazonServiceClient client = CreateS3(path, serviceUrlSetting, region ?? string.Empty, useSsl: true);
        var expected = new Uri(standardEndpoint ? StandardEndpoint : LibraryHttpsEndpoint);
        var resolved = new Uri(client.Config.DetermineServiceOperationEndpoint(new ServiceOperationEndpointParameters(new PutBucketRequest { BucketName = Bucket })).URL);

        Assert.Equal(expected.Scheme, resolved.Scheme);
        Assert.Equal(expected.Host, resolved.Host);
        Assert.Equal(expected.Port, resolved.Port);
        AssertExplicitHttpsConfiguration(client.Config, expected, standardEndpoint ? region : null, region);
        Assert.True(Assert.IsType<AmazonS3Config>(client.Config).ForcePathStyle);

        // The reflection fallback stand-in has the S3 configuration but does not expose S3 operations.
        if (client is IAmazonS3 s3)
        {
            var presigned = new Uri(s3.GetPreSignedURL(new GetPreSignedUrlRequest
            {
                BucketName = Bucket,
                Key = "probe-key",
                Expires = DateTime.UtcNow.AddMinutes(5),
                Protocol = standardEndpoint ? Amazon.S3.Protocol.HTTP : Amazon.S3.Protocol.HTTPS,
            }));
            Assert.Equal(expected.Scheme, presigned.Scheme);
            Assert.Equal(expected.Host, presigned.Host);
            Assert.Equal(expected.Port, presigned.Port);
            Assert.Equal("/probe-bucket/probe-key", presigned.AbsolutePath);
            Assert.Contains($"/{region ?? "us-west-2"}/s3/aws4_request", Uri.UnescapeDataString(presigned.Query), StringComparison.Ordinal);
        }
    }

    [Theory, InlineData(false), InlineData(true)]
    public void UseSsl_Without_The_ServiceUrl_Setting_Should_Still_Reject_A_Blank_Region(bool standardEndpoint)
    {
        if (standardEndpoint)
        {
            UseStandardEndpoint(Source.Variable, ambientRegion: true);
        }

        ISession session = CreateSession(serviceUrlSetting: false, string.Empty, useSsl: true);

        var exception = Assert.Throws<MisconfiguredClientException>(() => session.CreateClientByInterface<IAmazonS3>());
        Assert.Equal("RegionName must be set unless ConfigOptions.UseServiceUrl is true.", exception.Message);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void UseSsl_Should_Keep_Data_Plane_Clients_On_Explicit_Endpoints(bool standardEndpoint)
    {
        if (standardEndpoint)
        {
            UseStandardEndpoint(Source.Variable, ambientRegion: true);
        }

        var expected = new Uri(standardEndpoint ? StandardEndpoint : LibraryHttpsEndpoint);
        ISession session = CreateSession(serviceUrlSetting: false, "eu-central-1", useSsl: true);

        using AmazonServiceClient generic = session.CreateClientByInterface<IAmazonIotData>();
        using AmazonServiceClient byType = session.CreateClientByInterface(IotDataInterface);

        foreach (AmazonServiceClient client in new[] { generic, byType })
        {
            var resolved = new Uri(client.Config.DetermineServiceOperationEndpoint(new ServiceOperationEndpointParameters(new PublishRequest { Topic = "read-order" })).URL);
            Assert.Equal(expected.Scheme, resolved.Scheme);
            Assert.Equal(expected.Host, resolved.Host);
            Assert.Equal(expected.Port, resolved.Port);
            AssertExplicitHttpsConfiguration(client.Config, expected, regionEndpoint: null, "eu-central-1");
        }
    }

    private static void AssertExplicitHttpsConfiguration(IClientConfig config, Uri expected, string? regionEndpoint, string? authenticationRegion)
    {
        Assert.Equal(expected.AbsoluteUri, config.ServiceURL);
        Assert.True(string.IsNullOrEmpty(config.ProxyHost));
        Assert.Equal(regionEndpoint, config.RegionEndpoint?.SystemName);
        Assert.Equal(authenticationRegion, config.AuthenticationRegion);
        Assert.False(config.UseHttp);
        Assert.False(config.UseFIPSEndpoint);
        Assert.False(config.UseDualstackEndpoint);
        Assert.True(config.DisableHostPrefixInjection);
    }

    [Theory, MemberData(nameof(Sources))]
    public void A_Fresh_Config_With_No_Early_Read_Should_Keep_The_Standard_Endpoint(string source)
    {
        UseStandardEndpoint(source, ambientRegion: true);
        using var client = new AmazonS3Client(Credentials(), new AmazonS3Config { ForcePathStyle = true });

        Assert.Equal(StandardHost, ResolvedS3Host(client));
    }

    [Theory, MemberData(nameof(Sources))]
    public void B_Reading_ServiceURL_Before_The_Constructor_Should_Still_Lose_The_Standard_Endpoint(string source)
    {
        // The SDK behavior the library must avoid. If this row fails, the SDK no longer drops the endpoint: review the
        // read-order note in Session.ApplyEndpoint and ADR 0005.
        UseStandardEndpoint(source, ambientRegion: true);
        var config = new AmazonS3Config { ForcePathStyle = true };
        Assert.Equal(StandardEndpoint + "/", config.ServiceURL);

        using var client = new AmazonS3Client(Credentials(), config);

        Assert.Null(client.Config.ServiceURL);
        Assert.Equal("s3.eu-central-1.amazonaws.com", ResolvedS3Host(client));
    }

    [Theory, MemberData(nameof(Sources))]
    public void C_Setting_RegionEndpoint_Before_The_Read_Should_Keep_The_Standard_Endpoint(string source)
    {
        // The order Session.ApplyEndpoint uses with a RegionName.
        UseStandardEndpoint(source, ambientRegion: true);
        var config = new AmazonS3Config { ForcePathStyle = true, RegionEndpoint = RegionEndpoint.EUCentral1 };
        Assert.Equal(StandardEndpoint + "/", config.ServiceURL);

        using var client = new AmazonS3Client(Credentials(), config);

        Assert.Equal(StandardHost, ResolvedS3Host(client));
    }

    [Fact]
    public void D_An_Explicit_ServiceURL_Should_Survive_The_Constructor()
    {
        UseStandardEndpoint(Source.Variable, ambientRegion: true);
        using var client = new AmazonS3Client(Credentials(), new AmazonS3Config { ForcePathStyle = true, ServiceURL = "http://explicit-emulator:4566" });

        Assert.Equal("explicit-emulator", ResolvedS3Host(client));
    }

    [Theory, MemberData(nameof(Sources))]
    public void E_Reading_ServiceURL_After_The_Constructor_Should_Keep_The_Standard_Endpoint(string source)
    {
        UseStandardEndpoint(source, ambientRegion: true);
        var config = new AmazonS3Config { ForcePathStyle = true };
        using var client = new AmazonS3Client(Credentials(), config);

        Assert.Equal(StandardEndpoint + "/", config.ServiceURL);
        Assert.Equal(StandardHost, ResolvedS3Host(client));
    }

    [Theory, MemberData(nameof(Sources))]
    public void Blank_Region_Order_Should_Keep_The_Standard_Endpoint(string source)
    {
        // The order Session.ApplyEndpoint uses with a blank RegionName: ServiceURL = null stops the region probe first.
        UseStandardEndpoint(source, ambientRegion: true);
        var config = new AmazonS3Config { ForcePathStyle = true, ServiceURL = null };
        Assert.Equal(StandardEndpoint + "/", config.ServiceURL);

        using var client = new AmazonS3Client(Credentials(), config);

        Assert.Equal(StandardHost, ResolvedS3Host(client));
    }

    [Theory, MemberData(nameof(LibraryRows))]
    public void Library_Creation_Path_Should_Keep_The_Standard_Endpoint_Through_The_Constructor(string path, string source, bool serviceUrlSetting, bool blankRegion)
    {
        UseStandardEndpoint(source, ambientRegion: true);

        using AmazonServiceClient client = CreateS3(path, serviceUrlSetting, blankRegion ? string.Empty : "eu-central-1");

        Assert.Equal(StandardHost, ResolvedS3Host(client));
    }

    [Theory]
    [InlineData(Source.Variable, false, false)]
    [InlineData(Source.Variable, true, false)]
    [InlineData(Source.Variable, true, true)]
    [InlineData(Source.Profile, false, false)]
    [InlineData(Source.Profile, true, false)]
    [InlineData(Source.Profile, true, true)]
    public void Library_Reflection_Fallback_Should_Keep_The_Standard_Endpoint_Through_The_Constructor(string source, bool serviceUrlSetting, bool blankRegion)
    {
        // FallbackClient is private, so the generator leaves it to the reflection fallback (every path on net472).
#if NET10_0_OR_GREATER
        Assert.False(Utils.GeneratedClientRegistry.TryGetClient(FallbackClientType, out _));
#endif
        UseStandardEndpoint(source, ambientRegion: true);
        ISession session = CreateSession(serviceUrlSetting, blankRegion ? string.Empty : "eu-central-1");

        using AmazonServiceClient client = session.CreateClientByImplementation(FallbackClientType);
        // The control: the same types built directly, as the plain SDK would, keep the endpoint too (row A).
        using var direct = new FallbackClient(Credentials(), new AmazonS3Config { ForcePathStyle = true });

        Assert.IsType<FallbackClient>(client);
        Assert.Equal(StandardHost, ResolvedS3Host(client));
        Assert.Equal(StandardHost, ResolvedS3Host(direct));
    }

    [Theory]
    [InlineData(Source.Variable, false)]
    [InlineData(Source.Variable, true)]
    [InlineData(Source.Profile, false)]
    [InlineData(Source.Profile, true)]
    public void Library_Data_Plane_Client_Should_Keep_The_Standard_Endpoint_Through_The_Constructor(string source, bool serviceUrlSetting)
    {
        // The region-rejection check asks a fresh configuration; the live one keeps the endpoint it resolved.
        UseStandardEndpoint(source, ambientRegion: true);
        ISession session = CreateSession(serviceUrlSetting, "eu-central-1");

        using AmazonServiceClient generic = session.CreateClientByInterface<IAmazonIotData>();
        using AmazonServiceClient byType = session.CreateClientByInterface(IotDataInterface);

        Assert.Equal(StandardHost, ResolvedIotDataHost(generic));
        Assert.Equal(StandardHost, ResolvedIotDataHost(byType));
    }

    private static BasicAWSCredentials Credentials() => new("read-order-id", "read-order-secret");

    private static string ResolvedS3Host(AmazonServiceClient client) =>
        new Uri(client.Config.DetermineServiceOperationEndpoint(new ServiceOperationEndpointParameters(new PutBucketRequest { BucketName = Bucket })).URL).Host;

    private static string ResolvedIotDataHost(AmazonServiceClient client) =>
        new Uri(client.Config.DetermineServiceOperationEndpoint(new ServiceOperationEndpointParameters(new PublishRequest { Topic = "read-order" })).URL).Host;

    private static ISession CreateSession(bool serviceUrlSetting, string regionName, bool useSsl = false) =>
        SessionStandalone.Init()
                         .WithSessionOptions(new SessionOptions("read-order-id", "read-order-secret", "read-order-token", regionName))
                         .WithConfigurationOptions(new ConfigOptions("library-endpoint", useSsl, useLegacyPorts: false, edgePort: 4566, useServiceUrl: serviceUrlSetting))
                         .Create();

    private static AmazonServiceClient CreateS3(string path, bool serviceUrlSetting, string regionName, bool useSsl = false)
    {
        if (string.Equals(path, Path.DependencyInjection, StringComparison.Ordinal))
        {
            IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["LocalStack:UseLocalStack"] = "true",
                ["LocalStack:Session:RegionName"] = regionName,
                ["LocalStack:Config:LocalStackHost"] = "library-endpoint",
                ["LocalStack:Config:UseSsl"] = useSsl ? "true" : "false",
                ["LocalStack:Config:UseServiceUrl"] = serviceUrlSetting ? "true" : "false",
            }).Build();
            var services = new ServiceCollection();
            services.AddLocalStack(configuration);
            services.AddAwsService<IAmazonS3>();
            // The provider would dispose the client with it; this test disposes the client itself.
            ServiceProvider provider = services.BuildServiceProvider();
            return (AmazonServiceClient)provider.GetRequiredService<IAmazonS3>();
        }

        ISession session = CreateSession(serviceUrlSetting, regionName, useSsl);
        return path switch
        {
            Path.StaticFactory => session.CreateClientByInterface<IAmazonS3>(),
            Path.InterfaceType => session.CreateClientByInterface(S3Interface),
            Path.ImplementationGeneric => session.CreateClientByImplementation<AmazonS3Client>(),
            Path.ReflectionFallback => session.CreateClientByImplementation(FallbackClientType),
            _ => session.CreateClientByImplementation(S3Implementation),
        };
    }

    private void UseStandardEndpoint(string source, bool ambientRegion)
    {
        if (ambientRegion)
        {
            RegionTestEnvironment.SetAmbientRegion("eu-central-1");
        }

        if (string.Equals(source, Source.Variable, StringComparison.Ordinal))
        {
            RegionTestEnvironment.Set("AWS_ENDPOINT_URL", StandardEndpoint);
        }
        else
        {
            _environment.SetDefaultProfile($"endpoint_url = {StandardEndpoint}");
        }
    }

    /// <summary>An S3 client the generator does not register (it is private), so the library builds it by reflection.</summary>
    private sealed class FallbackClient : AmazonServiceClient
    {
        // The reflection fallback reads this private field by name, as it does on the SDK's own clients.
        private static readonly Amazon.Runtime.Internal.IServiceMetadata serviceMetadata = new FallbackMetadata();

        public FallbackClient(AWSCredentials credentials, AmazonS3Config clientConfig) : base(credentials, clientConfig)
        {
        }

        protected override void Dispose(bool disposing)
        {
            // Touches the field the fallback reads, which nothing else in this assembly refers to.
            GC.KeepAlive(serviceMetadata);
            base.Dispose(disposing);
        }
    }

    private sealed class FallbackMetadata : Amazon.Runtime.Internal.IServiceMetadata
    {
        public string ServiceId => "S3";

        public IDictionary<string, string> OperationNameMapping { get; } = new Dictionary<string, string>(StringComparer.Ordinal);
    }

    /// <summary>Where the AWS-standard endpoint comes from.</summary>
    private static class Source
    {
        public const string Variable = "AWS_ENDPOINT_URL";
        public const string Profile = "profile endpoint_url";
    }

    /// <summary>The library creation path a row uses.</summary>
    private static class Path
    {
        public const string StaticFactory = "CreateClientByInterface<T> (static factory on net10+)";
        public const string InterfaceType = "CreateClientByInterface(Type)";
        public const string ImplementationGeneric = "CreateClientByImplementation<T>";
        public const string ImplementationType = "CreateClientByImplementation(Type)";
        public const string DependencyInjection = "AddAwsService<T> (Extensions)";
        public const string ReflectionFallback = "reflection fallback";
    }
}
