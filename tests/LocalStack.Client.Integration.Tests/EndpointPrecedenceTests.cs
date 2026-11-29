using System.IO;
using Amazon.Runtime.Internal;

namespace LocalStack.Client.Integration.Tests;

public sealed class EndpointPrecedenceTests : IDisposable
{
    private readonly string _profileDirectory = Path.Combine(Path.GetTempPath(), "localstack-endpoint-precedence-" + Guid.NewGuid().ToString("N"));

    public EndpointPrecedenceTests()
    {
        Directory.CreateDirectory(_profileDirectory);
    }

    public void Dispose()
    {
        Directory.Delete(_profileDirectory, recursive: true);
    }

    [Fact]
    public void Service_Specific_Profile_Endpoint_Should_Move_Only_That_Service()
    {
        // The SDK treats the profile location as a credentials file and reads profile and services sections from the sibling config file.
        string credentials = Path.Combine(_profileDirectory, "credentials");
        File.WriteAllText(credentials, string.Empty);
        File.WriteAllText(Path.Combine(_profileDirectory, "config"),
            "[profile p3]\nservices = svc\n[services svc]\ns3 =\n  endpoint_url = http://b-host:4566\n");
        var config = new Config(new ConfigOptions());
        var session = new Session(new SessionOptions("fixture-id", "fixture-secret", "fixture-token", AssertAmazonClient.TestAwsRegion), config,
            new ProfileReflection(new Profile("p3", credentials)));

        using var s3 = (AmazonS3Client)session.CreateClientByInterface<IAmazonS3>();
        using var sns = (AmazonSimpleNotificationServiceClient)session.CreateClientByInterface<IAmazonSimpleNotificationService>();

        var s3Config = (AmazonS3Config)s3.Config;
        Assert.Equal("http://b-host:4566/", s3Config.ServiceURL);
        Assert.True(string.IsNullOrEmpty(s3Config.ProxyHost));
        Assert.True(s3Config.ForcePathStyle);
        Assert.Equal(AssertAmazonClient.TestAwsRegion, s3Config.AuthenticationRegion);

        AwsServiceEndpoint snsEndpoint = config.GetAwsServiceEndpoint(sns.Config.ServiceId)!;
        Assert.Null(sns.Config.ServiceURL);
        Assert.Equal(snsEndpoint.Host, sns.Config.ProxyHost);
        Assert.Equal(snsEndpoint.Port, sns.Config.ProxyPort);
    }

    /// <summary>Adds a profile to the default helper's configuration, as an application's customized helper could.</summary>
    private sealed class ProfileReflection : ISessionReflection
    {
        private readonly Utils.SessionReflection _inner = new();
        private readonly Profile _profile;

        public ProfileReflection(Profile profile)
        {
            _profile = profile;
        }

        public IServiceMetadata ExtractServiceMetadata<TClient>() where TClient : AmazonServiceClient => _inner.ExtractServiceMetadata<TClient>();

        public IServiceMetadata ExtractServiceMetadata(System.Type clientType) => _inner.ExtractServiceMetadata(clientType);

        public ClientConfig CreateClientConfig<TClient>() where TClient : AmazonServiceClient => CreateClientConfig(typeof(TClient));

        public ClientConfig CreateClientConfig(System.Type clientType)
        {
            ClientConfig config = _inner.CreateClientConfig(clientType);
            config.Profile = _profile;

            return config;
        }

        public bool SetForcePathStyle(ClientConfig clientConfig, bool value = true) => _inner.SetForcePathStyle(clientConfig, value);

        public void SetClientRegion(AmazonServiceClient amazonServiceClient, string systemName) => _inner.SetClientRegion(amazonServiceClient, systemName);
    }
}
