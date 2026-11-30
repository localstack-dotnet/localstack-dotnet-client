using System;
using System.Globalization;
using System.Linq;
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

namespace LocalStack.Client.DualConfigurationProbe;

internal static class Program
{
    private const string Region = "eu-central-1";

    public static async Task Main(string[] args)
    {
        // Every SDK client this probe builds, including the parameterless ones, may reach only the emulator.
        EmulatorEgressGuard.Install();
        string mode = args[0];
        string bucket = args[1];
        string topic = args[2];
        bool serviceEndpoint = bool.Parse(args[3]);
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        CancellationToken cancellationToken = timeout.Token;
        using var configuration = (ConfigurationRoot)new ConfigurationBuilder().AddEnvironmentVariables().Build();
        string endpoint = Required(configuration, "AWS_ENDPOINT_URL");
        AllowEmulator(configuration, endpoint);
        ValidateInputs(configuration, endpoint, mode, serviceEndpoint);

        var credentials = new BasicAWSCredentials("test", "test");
        using var seed = new AmazonS3Client(credentials, new AmazonS3Config
        {
            ServiceURL = endpoint,
            AuthenticationRegion = Region,
            ForcePathStyle = true,
        });
        using var cleanupSns = new AmazonSimpleNotificationServiceClient(credentials, new AmazonSimpleNotificationServiceConfig
        {
            ServiceURL = endpoint,
            AuthenticationRegion = Region,
        });

        bool bucketCreated = false;
        string? topicArn = null;
        try
        {
            // A separately configured SDK client seeds the marker before either consumer is constructed.
            await seed.PutBucketAsync(new PutBucketRequest { BucketName = bucket, UseClientRegion = true }, cancellationToken).ConfigureAwait(false);
            bucketCreated = true;

            topicArn = await ExerciseConsumersAsync(configuration, mode, bucket, topic, cancellationToken).ConfigureAwait(false);
            RequireRegionalTopicArn(topicArn);
            await CheckOrdinarySnsRegionAsync(topic + "-native", cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            using var cleanupTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            try
            {
                if (topicArn is not null)
                {
                    await cleanupSns.DeleteTopicAsync(topicArn, cleanupTimeout.Token).ConfigureAwait(false);
                }
            }
            finally
            {
                if (bucketCreated)
                {
                    await seed.DeleteBucketAsync(bucket, cleanupTimeout.Token).ConfigureAwait(false);
                }
            }
        }

        Console.WriteLine(args[4]);
    }

    // The AWS-standard endpoint and the Client's configured endpoint name the same emulator, possibly by different names.
    private static void AllowEmulator(IConfiguration configuration, string endpoint)
    {
        EmulatorEgressGuard.Allow(new Uri(endpoint));
        EmulatorEgressGuard.Allow(new UriBuilder(Uri.UriSchemeHttp, Required(configuration, "LocalStack:Config:LocalStackHost"),
            int.Parse(Required(configuration, "LocalStack:Config:EdgePort"), CultureInfo.InvariantCulture)).Uri);
    }

    private static async Task CheckOrdinarySnsRegionAsync(string topic, CancellationToken cancellationToken)
    {
        using var ordinary = new AmazonSimpleNotificationServiceClient();
        CreateTopicResponse result = await ordinary.CreateTopicAsync(topic, cancellationToken).ConfigureAwait(false);
        try
        {
            RequireRegionalTopicArn(result.TopicArn);
        }
        finally
        {
            using var cleanupDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await ordinary.DeleteTopicAsync(result.TopicArn, cleanupDeadline.Token).ConfigureAwait(false);
        }
    }

    private static void ValidateInputs(ConfigurationRoot configuration, string endpoint, string mode, bool serviceEndpoint)
    {
        string? s3Endpoint = configuration["AWS_ENDPOINT_URL_S3"];
        if (serviceEndpoint ? !string.Equals(endpoint, s3Endpoint, StringComparison.Ordinal) : s3Endpoint is not null)
        {
            throw new InvalidOperationException("The S3-specific endpoint must be absent or identical to the global endpoint.");
        }

        if (mode is not ("di" or "standalone"))
        {
            throw new ArgumentException("Unknown consumer mode.", nameof(mode));
        }
    }

    private static void RequireRegionalTopicArn(string topicArn)
    {
        string[] parts = topicArn.Split(':');
        if (parts.Length < 6 || !string.Equals(parts[0], "arn", StringComparison.Ordinal) ||
            !string.Equals(parts[2], "sns", StringComparison.Ordinal) ||
            !string.Equals(parts[3], Region, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"SNS returned an unexpected topic ARN: {topicArn}");
        }
    }

    private static async Task<string> ExerciseConsumersAsync(IConfiguration configuration, string mode, string bucket, string topic, CancellationToken cancellationToken)
    {
        var services = new ServiceCollection();
        services.AddLocalStack(configuration);
        services.AddAwsService<IAmazonS3>();
        services.AddAwsService<IAmazonSimpleNotificationService>();
        using ServiceProvider provider = services.BuildServiceProvider();
        ISession session = SessionStandalone.Init()
            .WithSessionOptions(new SessionOptions(
                Required(configuration, "LocalStack:Session:AwsAccessKeyId"),
                Required(configuration, "LocalStack:Session:AwsAccessKey"),
                Required(configuration, "LocalStack:Session:AwsSessionToken"),
                Required(configuration, "LocalStack:Session:RegionName")))
            .WithConfigurationOptions(new ConfigOptions(
                localStackHost: Required(configuration, "LocalStack:Config:LocalStackHost"),
                useSsl: bool.Parse(Required(configuration, "LocalStack:Config:UseSsl")),
                useLegacyPorts: bool.Parse(Required(configuration, "LocalStack:Config:UseLegacyPorts")),
                edgePort: int.Parse(Required(configuration, "LocalStack:Config:EdgePort"), CultureInfo.InvariantCulture)))
            .Create();

        bool useDi = string.Equals(mode, "di", StringComparison.Ordinal);
        using IAmazonS3 local = useDi
            ? provider.GetRequiredService<IAmazonS3>()
            : (IAmazonS3)session.CreateClientByInterface<IAmazonS3>();
        using IAmazonSimpleNotificationService sns = useDi
            ? provider.GetRequiredService<IAmazonSimpleNotificationService>()
            : (IAmazonSimpleNotificationService)session.CreateClientByInterface<IAmazonSimpleNotificationService>();
        using var ordinary = new AmazonS3Client();

        await RequireBucketAsync(local, bucket, "LocalStack client", cancellationToken).ConfigureAwait(false);
        await RequireBucketAsync(ordinary, bucket, "parameterless AWS client", cancellationToken).ConfigureAwait(false);

        CreateTopicResponse result = await sns.CreateTopicAsync(topic, cancellationToken).ConfigureAwait(false);
        return result.TopicArn;
    }

    private static async Task RequireBucketAsync(IAmazonS3 client, string expected, string name, CancellationToken cancellationToken)
    {
        ListBucketsResponse response = await client.ListBucketsAsync(cancellationToken).ConfigureAwait(false);
        if (response.Buckets is null || !response.Buckets.Any(bucket => string.Equals(bucket.BucketName, expected, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException($"{name} did not return the independently seeded bucket {expected}.");
        }
    }

    private static string Required(IConfiguration configuration, string key) =>
        configuration[key] ?? throw new InvalidOperationException($"Missing probe configuration: {key}");
}
