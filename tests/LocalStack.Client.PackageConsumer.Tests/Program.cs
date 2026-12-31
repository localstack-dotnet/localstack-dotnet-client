using System.Runtime.CompilerServices;
using Amazon.S3;
using Amazon.SQS;
using Amazon.SQS.Model;
using LocalStack.Client.Contracts;
using LocalStack.Client.Extensions;
using LocalStack.Tests.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

if (RuntimeFeature.IsDynamicCodeSupported)
{
    await Console.Error.WriteLineAsync("Expected a Native AOT executable.");
    return 1;
}

// Before anything of the AWS SDK, because the SDK keeps what it once read.
using var environment = new TestProcessEnvironment();

var configuration = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json")
    .Build();

// The consumer contract, unchanged from earlier versions.
var services = new ServiceCollection();
services.AddLocalStack(configuration);
services.AddAwsService<IAmazonS3>();
using var provider = services.BuildServiceProvider();
var s3 = provider.GetRequiredService<IAmazonS3>();

// A Type-based API: served by the source generator that arrives through the package.
var session = provider.GetRequiredService<ISession>();
using var configured = ((IConfigurableSession)session).CreateClientByInterface<IAmazonS3>(config =>
{
    config.Timeout = TimeSpan.FromSeconds(17);
    ((AmazonS3Config)config).ForcePathStyle = false;
});

if (configured.Config.Timeout != TimeSpan.FromSeconds(17))
{
    await Console.Error.WriteLineAsync("Expected the configured timeout to be preserved.");
    return 1;
}

if (!((AmazonS3Config)configured.Config).ForcePathStyle)
{
    await Console.Error.WriteLineAsync("Expected session-owned S3 path style to be reapplied.");
    return 1;
}
using var sqs = (IAmazonSQS)session.CreateClientByInterface(typeof(IAmazonSQS));
string serviceId = provider.GetRequiredService<ISessionReflection>().ExtractServiceMetadata(typeof(AmazonSQSClient)).ServiceId;

if (!((AmazonS3Config)s3.Config).ForcePathStyle || serviceId != "SQS" || sqs.Config.ProxyPort != 4566)
{
    await Console.Error.WriteLineAsync($"Unexpected configuration: pathStyle={((AmazonS3Config)s3.Config).ForcePathStyle} serviceId={serviceId} sqsPort={sqs.Config.ProxyPort}");
    return 1;
}

if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("LOCALSTACK_NATIVE_AOT_HOST")))
{
    EmulatorEgressGuard.Allow(new Uri("http://localhost:4566"));
    await s3.ListBucketsAsync();
    await sqs.ListQueuesAsync(new ListQueuesRequest());
}

Console.WriteLine("Package consumer passed.");
return 0;
