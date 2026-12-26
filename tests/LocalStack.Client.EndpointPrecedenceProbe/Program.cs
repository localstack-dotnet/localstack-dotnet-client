using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using LocalStack.Client;
using LocalStack.Client.Contracts;
using LocalStack.Client.Extensions;
using LocalStack.Client.Functional.Tests.Fixtures;
using LocalStack.Client.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LocalStack.Client.EndpointPrecedenceProbe;

/// <summary>
/// Runs one endpoint-precedence case against emulator A (the Client's endpoint) and emulator B (the AWS-standard endpoint).
/// </summary>
/// <remarks>
/// Command line: <c>&lt;case&gt; &lt;factory: di|standalone&gt; &lt;suffix&gt; &lt;successMessage&gt;</c>. The scenario sets each case's
/// inputs in the environment; the probe checks them, seeds both emulators with separately configured clients, then
/// observes where the client under test sends its requests and which region it signs for.
/// </remarks>
internal static class Program
{
    private const string Region = "eu-central-1";
    private const string AmbientRegion = "us-west-2";
    private const string MarkerKey = "marker.txt";
    // The SDK's default shared config file; the scenario maps it into the container for the profile case.
    private static readonly string ProfileFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".aws", "config");

    private static readonly string[] InputVariables =
    [
        "AWS_ENDPOINT_URL", "AWS_ENDPOINT_URL_S3", "AWS_ENDPOINT_URL_SNS", "AWS_IGNORE_CONFIGURED_ENDPOINT_URLS", "AWS_USE_FIPS_ENDPOINT",
        "AWS_USE_DUALSTACK_ENDPOINT", SettingVariable,
    ];

    // LocalStack:Config:UseServiceUrl as an environment variable; only P8 sets it, every other case runs both modes.
    private const string SettingVariable = "LocalStack__Config__UseServiceUrl";

    public static async Task Main(string[] args)
    {
        // Every SDK client this probe builds, including the seed clients, may reach only the two emulators.
        EmulatorEgressGuard.Install();
        string caseName = args[0];
        string factory = args[1];
        string suffix = args[2];
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        CancellationToken cancellationToken = timeout.Token;
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddEnvironmentVariables().Build();

        if (factory is not ("di" or "standalone"))
        {
            throw new ArgumentException("Unknown client factory.", nameof(args));
        }

        int edgePort = int.Parse(Required(configuration, "LocalStack:Config:EdgePort"), CultureInfo.InvariantCulture);
        var a = new Emulator("A", "a", new UriBuilder(Uri.UriSchemeHttp, Required(configuration, "LocalStack:Config:LocalStackHost"), edgePort).Uri, suffix);
        var b = new Emulator("B", "b", new Uri(Required(configuration, "PROBE_ENDPOINT_B")), suffix);
        EmulatorEgressGuard.Allow(a.Endpoint);
        EmulatorEgressGuard.Allow(b.Endpoint);
        ProbeCase probeCase = ProbeCase.Create(caseName, a, b);
        probeCase.ValidateInputs();

        var run = new ProbeRun();
        try
        {
            // Separately configured SDK clients seed both emulators before any client under test is built.
            await a.SeedAsync(cancellationToken).ConfigureAwait(false);
            await b.SeedAsync(cancellationToken).ConfigureAwait(false);

            await RunModesAsync(run, configuration, probeCase, factory, a, b, suffix, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // A cleanup failure is reported with the oracle failures instead of replacing them.
            using var cleanupDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            foreach (Emulator emulator in new[] { a, b })
            {
                try
                {
                    await emulator.CleanUpAsync(run.TopicArns, cleanupDeadline.Token).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is AmazonClientException or OperationCanceledException)
                {
                    string failure = $"cleanup: {emulator.Name} failed: {exception.GetType().Name}: {exception.Message}";
                    run.Failures.Add(failure);
                    await Console.Error.WriteLineAsync(failure).ConfigureAwait(false);
                }

                emulator.Dispose();
            }
        }

        if (run.Failures.Count > 0)
        {
            throw new InvalidOperationException($"Endpoint precedence case {caseName}/{factory} failed:\n  " + string.Join("\n  ", run.Failures));
        }

        Console.WriteLine(args[3]);
    }

    // The same container runs the case with the setting off and on, so both modes share the seeds and the ambient inputs.
    private static async Task RunModesAsync(ProbeRun run, IConfiguration configuration, ProbeCase probeCase, string factory, Emulator a, Emulator b, string suffix,
                                            CancellationToken cancellationToken)
    {
        foreach (bool setting in probeCase.Modes)
        {
            string mode = setting ? "setting-on" : "setting-off";
            IConfiguration modeConfiguration = setting && !probeCase.SettingInput
                ? new ConfigurationBuilder().AddConfiguration(configuration)
                                            .AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal) { ["LocalStack:Config:UseServiceUrl"] = "true" })
                                            .Build()
                : configuration;
            var failures = new List<string>();
            await RunAsync(run, failures, modeConfiguration, probeCase.ForSetting(setting, a), factory, a, b, $"epp-{suffix}-{mode}", $"presigned-put-{mode}.txt",
                cancellationToken).ConfigureAwait(false);
            run.Failures.AddRange(failures.Select(failure => $"[{mode}] {failure}"));
        }
    }

    private static async Task RunAsync(ProbeRun run, List<string> failures, IConfiguration configuration, ProbeCase probeCase, string factory, Emulator a,
                                       Emulator b, string topic, string putKey, CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        services.AddLocalStack(configuration);
        services.AddAwsService<IAmazonS3>();
        services.AddAwsService<IAmazonSimpleNotificationService>();
        using ServiceProvider provider = services.BuildServiceProvider();
        ISession session = SessionStandalone.Init()
            .WithSessionOptions(CreateSessionOptions(configuration, probeCase))
            .WithConfigurationOptions(new ConfigOptions(
                Required(configuration, "LocalStack:Config:LocalStackHost"),
                bool.Parse(Required(configuration, "LocalStack:Config:UseSsl")),
                int.Parse(Required(configuration, "LocalStack:Config:EdgePort"), CultureInfo.InvariantCulture),
                bool.Parse(configuration["LocalStack:Config:UseServiceUrl"] ?? "false")))
            .Create();

        bool useDi = string.Equals(factory, "di", StringComparison.Ordinal);
        using IAmazonS3 s3 = useDi
            ? provider.GetRequiredService<IAmazonS3>()
            : (IAmazonS3)session.CreateClientByInterface<IAmazonS3>();
        using IAmazonSimpleNotificationService sns = useDi
            ? provider.GetRequiredService<IAmazonSimpleNotificationService>()
            : (IAmazonSimpleNotificationService)session.CreateClientByInterface<IAmazonSimpleNotificationService>();

        CheckLogical(failures, "S3", (ClientConfig)s3.Config, probeCase.S3, a);
        CheckLogical(failures, "SNS", (ClientConfig)sns.Config, probeCase.Sns, a);
        await CheckBucketsAsync(failures, s3, probeCase.S3.Recipient, a, b, cancellationToken).ConfigureAwait(false);
        await CheckTopicAsync(run, failures, sns, topic, probeCase.Sns.Recipient, a, b, cancellationToken).ConfigureAwait(false);

        if (probeCase.Presign is { } presign)
        {
            await CheckPresignAsync(failures, s3, presign, probeCase.S3.Recipient, putKey, cancellationToken).ConfigureAwait(false);
        }

        if (probeCase.PlainSdkAgrees)
        {
            using var plainS3 = new AmazonS3Client();
            using var plainSns = new AmazonSimpleNotificationServiceClient();
            await CheckBucketsAsync(failures, plainS3, probeCase.S3.Recipient, a, b, cancellationToken).ConfigureAwait(false);
            await CheckTopicAsync(run, failures, plainSns, topic + "-plain", probeCase.Sns.Recipient, a, b, cancellationToken).ConfigureAwait(false);
        }
    }

    // In the identical cases the library has the credentials of the plain SDK clients. In the others it keeps its own defaults.
    private static SessionOptions CreateSessionOptions(IConfiguration configuration, ProbeCase probeCase)
    {
        string region = Required(configuration, "LocalStack:Session:RegionName");

        return probeCase.PlainSdkAgrees
            ? new SessionOptions(
                Required(configuration, "LocalStack:Session:AwsAccessKeyId"),
                Required(configuration, "LocalStack:Session:AwsAccessKey"),
                Required(configuration, "LocalStack:Session:AwsSessionToken"),
                region)
            : new SessionOptions(regionName: region);
    }

    private static void CheckLogical(List<string> failures, string service, ClientConfig config, Route expected, Emulator a)
    {
        string observed = $"ServiceURL={config.ServiceURL ?? "<null>"}, ProxyHost={config.ProxyHost ?? "<null>"}, ProxyPort={config.ProxyPort}";
        bool matches = expected.ByProxy
            ? string.IsNullOrEmpty(config.ServiceURL) && string.Equals(config.ProxyHost, a.Endpoint.Host, StringComparison.OrdinalIgnoreCase) &&
              config.ProxyPort == a.Endpoint.Port
            : string.Equals(config.ServiceURL, expected.Recipient.Endpoint.AbsoluteUri, StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(config.ProxyHost);

        if (!matches)
        {
            string wanted = expected.ByProxy ? $"the proxy to {a.Name} and no ServiceURL" : $"ServiceURL {expected.Recipient.Endpoint.AbsoluteUri} and no proxy";
            failures.Add($"logical: {service} expected {wanted}; observed {observed}");
        }
    }

    private static async Task CheckBucketsAsync(List<string> failures, IAmazonS3 s3, Emulator expected, Emulator a, Emulator b, CancellationToken cancellationToken)
    {
        try
        {
            ListBucketsResponse response = await s3.ListBucketsAsync(cancellationToken).ConfigureAwait(false);
            HashSet<string> names = new((response.Buckets ?? []).Select(bucket => bucket.BucketName), StringComparer.Ordinal);
            string seen = string.Join(",", new[] { a, b }.Where(emulator => names.Contains(emulator.Bucket)).Select(emulator => emulator.Name));

            if (!string.Equals(seen, expected.Name, StringComparison.Ordinal))
            {
                failures.Add($"physical: S3 expected only {expected.Name}'s marker bucket; observed markers of [{seen}]");
            }
        }
        catch (Exception exception) when (exception is AmazonClientException or ArgumentException)
        {
            failures.Add($"physical: S3 ListBuckets failed: {exception.GetType().Name}: {exception.Message}");
        }
    }

    private static async Task CheckTopicAsync(ProbeRun run, List<string> failures, IAmazonSimpleNotificationService sns, string topic, Emulator expected, Emulator a,
                                              Emulator b, CancellationToken cancellationToken)
    {
        string arn;
        try
        {
            CreateTopicResponse created = await sns.CreateTopicAsync(topic, cancellationToken).ConfigureAwait(false);
            arn = created.TopicArn;
        }
        catch (Exception exception) when (exception is AmazonClientException or ArgumentException)
        {
            failures.Add($"physical: SNS CreateTopic failed: {exception.GetType().Name}: {exception.Message}");
            return;
        }

        run.TopicArns.Add(arn);
        string? region = ArnRegion(arn);

        if (!string.Equals(region, Region, StringComparison.Ordinal))
        {
            failures.Add($"signing: SNS topic ARN region expected {Region}; observed '{region ?? "<unparsed>"}' ({arn})");
        }

        // An emulator files the topic under the region the request was signed for, so look it up there.
        var landed = new List<string>();
        foreach (Emulator emulator in new[] { a, b })
        {
            bool hasTopic = await emulator.HasTopicAsync(arn, cancellationToken).ConfigureAwait(false);

            if (hasTopic)
            {
                landed.Add(emulator.Name);
            }
        }

        string seen = string.Join(",", landed);

        if (!string.Equals(seen, expected.Name, StringComparison.Ordinal))
        {
            failures.Add($"physical: SNS topic expected only in {expected.Name}; observed in [{seen}]");
        }
    }

    /// <summary>The ARN's region field as returned, or null when the ARN has no such field.</summary>
    private static string? ArnRegion(string arn)
    {
        string[] parts = arn.Split(':');
        bool isSnsArn = parts.Length >= 6 && string.Equals(parts[0], "arn", StringComparison.Ordinal) && string.Equals(parts[2], "sns", StringComparison.Ordinal);

        return isSnsArn ? parts[3] : null;
    }

    private static async Task CheckPresignAsync(List<string> failures, IAmazonS3 s3, Presign presign, Emulator expected, string putKey, CancellationToken cancellationToken)
    {
        string getUrl;
        string putUrl;
        try
        {
            getUrl = await PresignAsync(s3, expected.Bucket, MarkerKey, HttpVerb.GET).ConfigureAwait(false);
            putUrl = await PresignAsync(s3, expected.Bucket, putKey, HttpVerb.PUT).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is AmazonClientException or ArgumentException)
        {
            failures.Add($"presign: GetPreSignedURL failed: {exception.GetType().Name}: {exception.Message}");
            return;
        }

        bool hostsMatch = CheckPresignedUrls(failures, presign, getUrl, putUrl);

        // Send only to the expected emulator: a URL that names another host, such as the AWS host, is never requested.
        if (!presign.Send || !hostsMatch)
        {
            return;
        }

        // The presigned requests go straight to their host, so they show which emulator the URL names.
        using var http = new HttpClient();
        try
        {
            string body = await http.GetStringAsync(new Uri(getUrl), cancellationToken).ConfigureAwait(false);

            if (!string.Equals(body, expected.MarkerContent, StringComparison.Ordinal))
            {
                failures.Add($"presign: GET expected {expected.Name}'s marker; observed '{body}'");
            }

            string content = $"presigned-put-{expected.Name}";
            using var putContent = new ByteArrayContent(Encoding.UTF8.GetBytes(content));
            using HttpResponseMessage put = await http.PutAsync(new Uri(putUrl), putContent, cancellationToken).ConfigureAwait(false);
            put.EnsureSuccessStatusCode();
            string stored = await expected.ReadObjectAsync(putKey, cancellationToken).ConfigureAwait(false);

            if (!string.Equals(stored, content, StringComparison.Ordinal))
            {
                failures.Add($"presign: PUT expected to land in {expected.Name}; {expected.Name} returned '{stored}'");
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or AmazonClientException)
        {
            failures.Add($"presign: HTTP request failed: {exception.GetType().Name}: {exception.Message}");
        }
    }

    /// <summary>Checks the host and credential scope of both presigned URLs; returns whether both name the expected host.</summary>
    private static bool CheckPresignedUrls(List<string> failures, Presign presign, string getUrl, string putUrl)
    {
        bool hostsMatch = true;
        foreach ((string verb, string url) in new[] { ("GET", getUrl), ("PUT", putUrl) })
        {
            var uri = new Uri(url);
            string authority = uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";

            if (!string.Equals(authority, presign.Authority, StringComparison.OrdinalIgnoreCase))
            {
                hostsMatch = false;
                failures.Add($"presign: {verb} host expected {presign.Authority}; observed {authority}");
            }

            string credential = Uri.UnescapeDataString(uri.Query);

            if (!credential.Contains($"/{Region}/s3/", StringComparison.Ordinal))
            {
                string scope = credential.Split('&').FirstOrDefault(part => part.Contains("X-Amz-Credential", StringComparison.Ordinal)) ?? "<missing>";
                failures.Add($"presign: {verb} credential scope expected /{Region}/s3/; observed {scope}");
            }
        }

        return hostsMatch;
    }

    private static Task<string> PresignAsync(IAmazonS3 s3, string bucket, string key, HttpVerb verb) =>
        s3.GetPreSignedURLAsync(new GetPreSignedUrlRequest
        {
            BucketName = bucket,
            Key = key,
            Verb = verb,
            Protocol = Protocol.HTTP,
            Expires = DateTime.UtcNow.AddMinutes(10),
        });

    private static string Required(IConfiguration configuration, string key) =>
        configuration[key] ?? throw new InvalidOperationException($"Missing probe configuration: {key}");

    /// <summary>What one case observed: its failures, and the topics it created for cleanup.</summary>
    private sealed class ProbeRun
    {
        public List<string> Failures { get; } = [];

        public List<string> TopicArns { get; } = [];
    }

    /// <summary>Which emulator a client must reach, and whether through the proxy or its <c>ServiceURL</c>.</summary>
    private sealed record Route(Emulator Recipient, bool ByProxy);

    /// <summary>The host a presigned URL must name, and whether it is safe to send (never to the AWS host).</summary>
    private sealed record Presign(string Authority, bool Send);

    /// <summary>One case: its inputs and what it expects with the setting off. <see cref="ForSetting" /> derives the setting-on expectation.</summary>
    private sealed record ProbeCase(string Name, IReadOnlyDictionary<string, string?> Inputs, bool ProfileEndpoint, bool SettingInput, Route S3, Route Sns,
                                    Presign? Presign)
    {
        /// <summary>
        /// Whether the environment names the Client's own endpoint and region, as Aspire Hosting sets it. A plain SDK client then
        /// reaches the same emulator and signs for the same region.
        /// </summary>
        public bool PlainSdkAgrees { get; private init; }

        /// <summary>P8 takes the setting from its environment; every other case runs with the setting off, then on.</summary>
        public IReadOnlyList<bool> Modes => SettingInput ? [true] : [false, true];

        /// <summary>With the setting on, a client that would use the proxy to A uses A's service URL, and so does its presigned URL.</summary>
        public ProbeCase ForSetting(bool setting, Emulator a)
        {
            if (!setting)
            {
                return this;
            }

            Route Explicit(Route route) => route.ByProxy ? new Route(a, ByProxy: false) : route;
            Presign? presign = S3.ByProxy && Presign is not null ? new Presign(a.Authority, Send: true) : Presign;
            return this with { S3 = Explicit(S3), Sns = Explicit(Sns), Presign = presign };
        }

        public static ProbeCase Create(string name, Emulator a, Emulator b)
        {
            string endpointA = a.Endpoint.AbsoluteUri.TrimEnd('/');
            string endpointB = b.Endpoint.AbsoluteUri.TrimEnd('/');
            var proxyA = new Route(a, ByProxy: true);
            var urlA = new Route(a, ByProxy: false);
            var urlB = new Route(b, ByProxy: false);
            var sendB = new Presign(b.Authority, Send: true);

            return name switch
            {
                "p1-global" => new(name, Env(("AWS_ENDPOINT_URL", endpointB)), false, false, urlB, urlB, sendB),
                "p2-service" => new(name, Env(("AWS_ENDPOINT_URL_S3", endpointB)), false, false, urlB, proxyA, null),
                "p3-both" => new(name, Env(("AWS_ENDPOINT_URL", endpointA), ("AWS_ENDPOINT_URL_S3", endpointB)), false, false, urlB, urlA, null),
                "p4-profile" => new(name, Env(), true, false, urlB, urlB, null),
                "p5-ignore" => new(name, Env(("AWS_ENDPOINT_URL", endpointB), ("AWS_IGNORE_CONFIGURED_ENDPOINT_URLS", "true")), false, false, proxyA, proxyA, null),
                "p6-empty" => new(name, Env(("AWS_ENDPOINT_URL", string.Empty)), false, false, proxyA, proxyA, null),
                "p7-empty-service" => new(name, Env(("AWS_ENDPOINT_URL", endpointB), ("AWS_ENDPOINT_URL_S3", string.Empty)), false, false, proxyA, urlB, null),
                "p8-service-url" => new(name, Env((SettingVariable, "true")), false, true, urlA, urlA, new Presign(a.Authority, Send: true)),
                "p9-default" => new(name, Env(), false, false, proxyA, proxyA, new Presign($"s3.{Region}.amazonaws.com", Send: false)),
                "p11-fips" => new(name, Env(("AWS_ENDPOINT_URL", endpointA), ("AWS_USE_FIPS_ENDPOINT", "true")), false, false, urlA, urlA, null),
                "p11-dualstack" => new(name, Env(("AWS_ENDPOINT_URL", endpointA), ("AWS_USE_DUALSTACK_ENDPOINT", "true")), false, false, urlA, urlA, null),
                "p12-identical-region" => new(name, Env(("AWS_ENDPOINT_URL", endpointA)), false, false, urlA, urlA, null),
                "identical" => new(name, Env(("AWS_ENDPOINT_URL", endpointA)), false, false, urlA, urlA, null) { PlainSdkAgrees = true },
                "identical-service" => new(name, Env(("AWS_ENDPOINT_URL", endpointA), ("AWS_ENDPOINT_URL_S3", endpointA)), false, false, urlA, urlA, null)
                {
                    PlainSdkAgrees = true,
                },
                _ => throw new ArgumentException($"Unknown endpoint precedence case {name}.", nameof(name)),
            };
        }

        /// <summary>Fails when the scenario did not set exactly this case's inputs, so a mis-wired case cannot pass.</summary>
        public void ValidateInputs()
        {
            foreach (string variable in InputVariables)
            {
                Inputs.TryGetValue(variable, out string? expected);

                if (!string.Equals(Environment.GetEnvironmentVariable(variable), expected, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Case {Name}: the input {variable} does not match the case definition.");
                }
            }

            string expectedRegion = PlainSdkAgrees ? Region : AmbientRegion;

            if (File.Exists(ProfileFile) != ProfileEndpoint ||
                !string.Equals(Environment.GetEnvironmentVariable("AWS_REGION"), expectedRegion, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Case {Name}: the shared config file or the ambient region does not match the case definition.");
            }
        }

        private static Dictionary<string, string?> Env(params (string Name, string Value)[] variables) =>
            variables.ToDictionary(variable => variable.Name, variable => (string?)variable.Value, StringComparer.Ordinal);
    }

    /// <summary>One emulator, with its own separately configured seed clients and marker resources.</summary>
    private sealed class Emulator : IDisposable
    {
        private readonly AWSCredentials _credentials = new BasicAWSCredentials("test", "test");
        private readonly AmazonS3Client _s3;
        private bool _seeded;

        public Emulator(string name, string label, Uri endpoint, string suffix)
        {
            Name = name;
            Endpoint = endpoint;
            Bucket = $"epp-{label}-{suffix}";
            MarkerContent = $"marker-{name}-{suffix}";
            // Explicit FIPS and dual-stack values keep the P11 environment from rejecting these custom endpoints.
            _s3 = new AmazonS3Client(_credentials, new AmazonS3Config
            {
                ServiceURL = endpoint.AbsoluteUri, AuthenticationRegion = Region, ForcePathStyle = true, UseFIPSEndpoint = false, UseDualstackEndpoint = false,
            });
        }

        public string Name { get; }

        public Uri Endpoint { get; }

        public string Authority => $"{Endpoint.Host}:{Endpoint.Port}";

        public string Bucket { get; }

        public string MarkerContent { get; }

        public async Task SeedAsync(CancellationToken cancellationToken)
        {
            // An explicit location: the client's own region would come from the ambient AWS_REGION, not the signing region.
            await _s3.PutBucketAsync(new PutBucketRequest { BucketName = Bucket, BucketRegionName = Region }, cancellationToken).ConfigureAwait(false);
            _seeded = true;
            await _s3.PutObjectAsync(new PutObjectRequest { BucketName = Bucket, Key = MarkerKey, ContentBody = MarkerContent }, cancellationToken)
                     .ConfigureAwait(false);
        }

        public async Task<bool> HasTopicAsync(string topicArn, CancellationToken cancellationToken)
        {
            using AmazonSimpleNotificationServiceClient sns = CreateSns(LookupRegion(topicArn));
            return await ContainsTopicAsync(sns, topicArn, cancellationToken).ConfigureAwait(false);
        }

        public async Task<string> ReadObjectAsync(string key, CancellationToken cancellationToken)
        {
            using GetObjectResponse response = await _s3.GetObjectAsync(Bucket, key, cancellationToken).ConfigureAwait(false);
            using var reader = new StreamReader(response.ResponseStream);
            return await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>Deletes the case's topics (each can land on either emulator, so both check) and the seeded bucket.</summary>
        public async Task CleanUpAsync(IEnumerable<string> topicArns, CancellationToken cancellationToken)
        {
            foreach (string topicArn in topicArns)
            {
                using AmazonSimpleNotificationServiceClient sns = CreateSns(LookupRegion(topicArn));

                bool hasTopic = await ContainsTopicAsync(sns, topicArn, cancellationToken).ConfigureAwait(false);

                if (hasTopic)
                {
                    await sns.DeleteTopicAsync(topicArn, cancellationToken).ConfigureAwait(false);
                }
            }

            if (!_seeded)
            {
                return;
            }

            ListObjectsV2Response objects = await _s3.ListObjectsV2Async(new ListObjectsV2Request { BucketName = Bucket }, cancellationToken).ConfigureAwait(false);
            foreach (S3Object item in objects.S3Objects ?? [])
            {
                await _s3.DeleteObjectAsync(Bucket, item.Key, cancellationToken).ConfigureAwait(false);
            }

            await _s3.DeleteBucketAsync(Bucket, cancellationToken).ConfigureAwait(false);
        }

        public void Dispose() => _s3.Dispose();

        private static async Task<bool> ContainsTopicAsync(AmazonSimpleNotificationServiceClient sns, string topicArn, CancellationToken cancellationToken)
        {
            string? nextToken = null;
            do
            {
                ListTopicsResponse page = await sns.ListTopicsAsync(nextToken, cancellationToken).ConfigureAwait(false);

                if ((page.Topics ?? []).Exists(item => string.Equals(item.TopicArn, topicArn, StringComparison.Ordinal)))
                {
                    return true;
                }

                nextToken = page.NextToken;
            }
            while (!string.IsNullOrEmpty(nextToken));

            return false;
        }

        /// <summary>The region to look a topic up in: the ARN's region, or the signing region when the ARN carries none.</summary>
        private static string LookupRegion(string arn) => ArnRegion(arn) is { Length: > 0 } region ? region : Region;

        private AmazonSimpleNotificationServiceClient CreateSns(string region) =>
            new(_credentials, new AmazonSimpleNotificationServiceConfig
            {
                ServiceURL = Endpoint.AbsoluteUri, AuthenticationRegion = region, UseFIPSEndpoint = false, UseDualstackEndpoint = false,
            });
    }
}
