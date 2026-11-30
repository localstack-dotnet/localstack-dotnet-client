using System.IO;
using Amazon.Runtime.Internal;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class EndpointPrecedenceTests : IDisposable
{
    // A set AWS_CONFIG_FILE would make the SDK read it instead of the config file beside the profile location; the scope
    // clears it and every other variable that moves an endpoint or region, and restores them without reading them out.
    private static readonly string[] IsolatedVariables =
    [
        "AWS_CONFIG_FILE", "AWS_SHARED_CREDENTIALS_FILE", "AWS_PROFILE", "AWS_REGION", "AWS_DEFAULT_REGION", "AWS_ENDPOINT_URL", "AWS_ENDPOINT_URL_S3",
        "AWS_ENDPOINT_URL_SNS", "AWS_IGNORE_CONFIGURED_ENDPOINT_URLS", "AWS_USE_FIPS_ENDPOINT", "AWS_USE_DUALSTACK_ENDPOINT", "AWS_EC2_METADATA_DISABLED",
    ];

    private readonly ProcessEnvironmentScope _environment = new(IsolatedVariables);
    private readonly string _profileDirectory = Path.Combine(Path.GetTempPath(), "localstack-endpoint-precedence-" + Guid.NewGuid().ToString("N"));

    public EndpointPrecedenceTests()
    {
        Environment.SetEnvironmentVariable("AWS_EC2_METADATA_DISABLED", "true");
        Directory.CreateDirectory(_profileDirectory);
    }

    public void Dispose()
    {
        _environment.Dispose();
        Directory.Delete(_profileDirectory, recursive: true);
    }

    [Theory, InlineData(false), InlineData(true)]
    public void Service_Specific_Profile_Endpoint_Should_Move_Only_That_Service(bool serviceUrlSetting)
    {
        // The SDK treats the profile location as a credentials file and reads profile and services sections from the sibling config file.
        string credentials = Path.Combine(_profileDirectory, "credentials");
        File.WriteAllText(credentials, string.Empty);
        File.WriteAllText(Path.Combine(_profileDirectory, "config"),
            "[profile p3]\nservices = svc\n[services svc]\ns3 =\n  endpoint_url = http://b-host:4566\n");
        var config = new Config(serviceUrlSetting ? AssertAmazonClient.ServiceUrlSettingOptions() : new ConfigOptions(useSsl: AssertAmazonClient.UseSsl));
        var session = new Session(new SessionOptions("fixture-id", "fixture-secret", "fixture-token", AssertAmazonClient.TestAwsRegion), config,
            new ProfileSessionReflection(new Profile("p3", credentials)));

        using var s3 = (AmazonS3Client)session.CreateClientByInterface<IAmazonS3>();
        using var sns = (AmazonSimpleNotificationServiceClient)session.CreateClientByInterface<IAmazonSimpleNotificationService>();

        var s3Config = (AmazonS3Config)s3.Config;
        Assert.Equal("http://b-host:4566/", s3Config.ServiceURL);
        Assert.True(string.IsNullOrEmpty(s3Config.ProxyHost));
        Assert.True(s3Config.ForcePathStyle);
        Assert.Equal(AssertAmazonClient.TestAwsRegion, s3Config.AuthenticationRegion);

        // The other service keeps the Client's endpoint: through the proxy, or through its service URL with the setting on.
        AwsServiceEndpoint snsEndpoint = config.GetAwsServiceEndpoint(sns.Config.ServiceId)!;
        if (serviceUrlSetting)
        {
            Assert.Equal(snsEndpoint.ServiceUrl.AbsoluteUri, sns.Config.ServiceURL);
            Assert.True(string.IsNullOrEmpty(sns.Config.ProxyHost));
            Assert.Equal(AssertAmazonClient.TestAwsRegion, sns.Config.AuthenticationRegion);
        }
        else
        {
            Assert.Null(sns.Config.ServiceURL);
            Assert.Equal(snsEndpoint.Host, sns.Config.ProxyHost);
            Assert.Equal(snsEndpoint.Port, sns.Config.ProxyPort);
        }
    }
}
