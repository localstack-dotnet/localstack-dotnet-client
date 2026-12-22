namespace LocalStack.Client.Extensions.Tests;

public class ServiceCollectionExtensionsTests
{
    [Theory, InlineData("true"), InlineData("false"), InlineData("yes")]
    public void AddLocalStack_Should_Ignore_A_Leftover_UseLegacyPorts_Key_Of_Any_Value(string value)
    {
        const int edgePort = 1245;
        var settings = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["LocalStack:Config:UseLegacyPorts"] = value,
            ["LocalStack:Config:EdgePort"] = edgePort.ToString(CultureInfo.InvariantCulture),
        };
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        using ServiceProvider provider = new ServiceCollection().AddLocalStack(configuration).BuildServiceProvider();

        var config = provider.GetRequiredService<IConfig>();
        AwsServiceEndpoint? endpoint = config.GetAwsServiceEndpoint("S3");

        Assert.NotNull(endpoint);
        Assert.Equal(edgePort, endpoint.Port);
    }

    [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true), InlineData(true, true)]
    public void GetRequiredService_Should_Use_Suitable_ClientFactory_To_Create_AwsService_By_UseLocalStack_Value(
        bool useLocalStack, bool useAlternateNameAddServiceMethod)
    {
        int sessionInvolved = useLocalStack ? 1 : 0;
        int awsClientFactoryInvolved = useLocalStack ? 0 : 1;

        var configurationValue = new Dictionary<string, string?>(StringComparer.Ordinal) { { "LocalStack:UseLocalStack", useLocalStack.ToString() } };
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(configurationValue).Build();

        var mockSession = new Mock<ISession>(MockBehavior.Strict);
        var mockClientFactory = new Mock<IAwsClientFactoryWrapper>(MockBehavior.Strict);

        ISession mockSessionObject = mockSession.Object;
        IAwsClientFactoryWrapper mockAwsClientFactoryWrapper = mockClientFactory.Object;

        IServiceCollection serviceCollection = new ServiceCollection();
        serviceCollection.AddLocalStack(configuration)
                         .Replace(ServiceDescriptor.Singleton(_ => mockSessionObject))
                         .Replace(ServiceDescriptor.Singleton(_ => mockAwsClientFactoryWrapper));

        if (!useAlternateNameAddServiceMethod)
        {
            serviceCollection.AddAwsService<IMockAmazonService>();
        }
        else
        {
            serviceCollection.AddAWSServiceLocalStack<IMockAmazonService>();
        }

        ServiceProvider provider = serviceCollection.BuildServiceProvider();

        mockSession.Setup(session => session.CreateClientByInterface<IMockAmazonService>())
                   .Returns(() => new MockAmazonServiceClient("tsada", "sadasdas", "sadasda", MockClientConfig.CreateDefaultMockClientConfig()));
        mockClientFactory.Setup(wrapper => wrapper.CreateServiceClient<IMockAmazonService>(It.IsAny<IServiceProvider>(), It.IsAny<AWSOptions>()))
                         .Returns(() => new MockAmazonServiceClient("tsada", "sadasdas", "sadasda", MockClientConfig.CreateDefaultMockClientConfig()));

        var mockAmazonService = provider.GetRequiredService<IMockAmazonService>();

        Assert.NotNull(mockAmazonService);

        mockClientFactory.Verify(wrapper => wrapper.CreateServiceClient<IMockAmazonService>(It.IsAny<IServiceProvider>(), It.IsAny<AWSOptions>()),
                                 Times.Exactly(awsClientFactoryInvolved));
        mockSession.Verify(session => session.CreateClientByInterface<IMockAmazonService>(), Times.Exactly(sessionInvolved));
    }

    [Theory, InlineData(false), InlineData(true)]
    public void AddAwsService_Should_Select_The_Endpoint_Mode_From_The_UseServiceUrl_Setting(bool useServiceUrl)
    {
        var configurationValue = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            { "LocalStack:UseLocalStack", "true" }, { "LocalStack:Config:UseServiceUrl", useServiceUrl ? "true" : "false" },
        };
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(configurationValue).Build();
        IServiceCollection serviceCollection = new ServiceCollection().AddLocalStack(configuration).AddAwsService<IAmazonS3>();
        using ServiceProvider provider = serviceCollection.BuildServiceProvider();

        IClientConfig clientConfig = provider.GetRequiredService<IAmazonS3>().Config;
        AwsServiceEndpoint endpoint = provider.GetRequiredService<IConfig>().GetAwsServiceEndpoint(clientConfig.ServiceId)!;

        if (useServiceUrl)
        {
            Assert.Equal(endpoint.ServiceUrl.AbsoluteUri, clientConfig.ServiceURL);
            Assert.True(string.IsNullOrEmpty(clientConfig.ProxyHost));
            Assert.Equal(Constants.RegionName, clientConfig.AuthenticationRegion);
        }
        else
        {
            Assert.Null(clientConfig.ServiceURL);
            Assert.Equal(endpoint.Host, clientConfig.ProxyHost);
            Assert.Equal(RegionEndpoint.GetBySystemName(Constants.RegionName), clientConfig.RegionEndpoint);
        }
    }
}
