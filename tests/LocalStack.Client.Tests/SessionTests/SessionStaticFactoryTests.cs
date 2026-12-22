#if NET10_0_OR_GREATER
namespace LocalStack.Client.Tests.SessionTests;

public class SessionStaticFactoryTests
{
    [Fact]
    public void Configure_Callback_Should_Run_On_The_Resolved_Config_Before_The_Static_Factory()
    {
        Session session = CreateSession(useServiceUrl: true);
        FactoryCreatedMockClient.RecordedConfig = null;
        int calls = 0;
        using AmazonServiceClient client = session.CreateClientByInterface<IMockFactoryAmazonService>(config =>
        {
            calls++;
            Assert.Null(FactoryCreatedMockClient.RecordedConfig);
            Assert.Equal("http://localhost:1234/", config.ServiceURL);
            config.Timeout = TimeSpan.FromSeconds(9);
        });

        Assert.Equal(1, calls);
        Assert.Same(FactoryCreatedMockClient.RecordedConfig, client.Config);
        Assert.Equal(TimeSpan.FromSeconds(9), client.Config.Timeout);
    }

    [Fact]
    public void CreateClientByInterface_Should_Use_The_Static_Factory_When_The_Client_Name_Does_Not_Follow_The_Convention()
    {
        Session session = CreateSession();

        using AmazonServiceClient client = session.CreateClientByInterface<IMockFactoryAmazonService>();

        ImmutableCredentials credentials = Assert.IsType<FactoryCreatedMockClient>(client).AwsCredentials.GetCredentials();
        Assert.Equal("fixture-id", credentials.AccessKey);
        Assert.Equal("fixture-secret", credentials.SecretKey);
        Assert.Equal("fixture-token", credentials.Token);
        Assert.True(client.Config.UseHttp);
        Assert.Equal("localhost", client.Config.ProxyHost);
        Assert.Equal(1234, client.Config.ProxyPort);
        Assert.Equal(RegionEndpoint.EUWest2, client.Config.RegionEndpoint);
    }

    [Fact]
    public void CreateClientByInterface_Should_Wrap_Static_Factory_Failures_In_TargetInvocationException()
    {
        Session session = CreateSession();

        TargetInvocationException exception = Assert.Throws<TargetInvocationException>(() => session.CreateClientByInterface<IMockThrowingFactoryAmazonService>());

        Assert.Same(IMockThrowingFactoryAmazonService.Failure, exception.InnerException);
    }

    [Fact]
    public void CreateClientByInterface_Should_Pass_The_Configured_ClientConfig_To_The_Static_Factory()
    {
        Session session = CreateSession(useServiceUrl: true);
        FactoryCreatedMockClient.RecordedConfig = null;

        using AmazonServiceClient client = session.CreateClientByInterface<IMockFactoryAmazonService>();

        Assert.Same(FactoryCreatedMockClient.RecordedConfig, client.Config);
        Assert.Equal("http://localhost:1234/", client.Config.ServiceURL);
    }

    private static Session CreateSession(bool useServiceUrl = false)
    {
        var config = new Mock<Contracts.IConfig>(MockBehavior.Strict);
        config.Setup(value => value.GetAwsServiceEndpoint(MockServiceMetadata.MockServiceId)).Returns(new MockAwsServiceEndpoint());
        config.Setup(value => value.GetConfigOptions())
              .Returns(new ConfigOptions(Constants.LocalStackHost, Constants.UseSsl, Constants.EdgePort, useServiceUrl));
        return new Session(new SessionOptions("fixture-id", "fixture-secret", "fixture-token", "eu-west-2"), config.Object, new SessionReflection());
    }
}
#endif
