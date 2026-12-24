using System.IO;
using Amazon.Runtime.Internal;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class EndpointPrecedenceTests : IDisposable
{
    private readonly ProcessEnvironmentScope _environment = ProcessEnvironmentScope.ForEndpointTests();
    private readonly string _profileDirectory = Path.Combine(Path.GetTempPath(), "localstack-endpoint-precedence-" + Guid.NewGuid().ToString("N"));

    public EndpointPrecedenceTests()
    {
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

        // The other service keeps the configured endpoint: through its service URL with the setting on, otherwise through the proxy.
        if (serviceUrlSetting)
        {
            Assert.Equal("http://localhost.localstack.cloud:4566/", sns.Config.ServiceURL);
            Assert.True(string.IsNullOrEmpty(sns.Config.ProxyHost));
            Assert.Null(sns.Config.RegionEndpoint);
            Assert.Equal(AssertAmazonClient.TestAwsRegion, sns.Config.AuthenticationRegion);
        }
        else
        {
            Assert.Null(sns.Config.ServiceURL);
            Assert.Equal("localhost.localstack.cloud", sns.Config.ProxyHost);
            Assert.Equal(4566, sns.Config.ProxyPort);
            Assert.Equal(AssertAmazonClient.TestAwsRegion, sns.Config.RegionEndpoint.SystemName);
        }
    }
}
