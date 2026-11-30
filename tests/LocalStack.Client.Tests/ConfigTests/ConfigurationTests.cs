namespace LocalStack.Client.Tests.ConfigTests;

public class ConfigurationTests
{
    [Fact]
    public void Every_Endpoint_Should_Use_The_Edge_Port()
    {
        const int edgePort = 1234;
        const string host = "fixture-host";
        var options = new ConfigOptions(host, useSsl: true, edgePort: edgePort);
        options.ApplyConfiguration(useLegacyPorts: true);
        var config = new Config(options);

        Assert.All(AwsServiceEndpointMetadata.All, metadata =>
        {
            AwsServiceEndpoint? endpoint = config.GetAwsServiceEndpoint(metadata.Enum);

            Assert.NotNull(endpoint);
            Assert.Equal(edgePort, endpoint.Port);
            Assert.Equal($"https://{host}:{edgePort}/", endpoint.ServiceUrl.AbsoluteUri);
        });
    }

    [Fact]
    public void GetServiceUrl_Should_Use_The_Default_Edge_Port_When_The_Port_Is_Null()
    {
        Uri url = AwsServiceEndpointMetadata.S3.GetServiceUrl("http", "fixture-host");

        Assert.Equal("http://fixture-host:4566/", url.AbsoluteUri);
    }

    [Fact]
    public void GetAwsServiceEndpoint_Should_Return_AwsServiceEndpoint_That_Host_Property_Equals_Set_LocalStackHost_Property_Of_ConfigOptions()
    {
        const string localStackHost = "myLocalHost";

        var config = new Config(new ConfigOptions(localStackHost));
        AwsServiceEndpoint? awsServiceEndpoint = config.GetAwsServiceEndpoint(AwsService.ApiGateway);

        Assert.NotNull(awsServiceEndpoint);
        Assert.Equal(localStackHost, awsServiceEndpoint.Host);

        awsServiceEndpoint = config.GetAwsServiceEndpoint("ApiGatewayV2");

        Assert.NotNull(awsServiceEndpoint);
        Assert.Equal(localStackHost, awsServiceEndpoint.Host);
    }

    [Fact]
    public void GetAwsServiceEndpoints_Should_Return_List_Of_AwsServiceEndpoint_That_Host_Property_Of_Every_Item_Equals_By_Set_LocalStackHost_Property_Of_ConfigOptions()
    {
        const string localStackHost = "myLocalHost";

        var config = new Config(new ConfigOptions(localStackHost));
        IList<AwsServiceEndpoint> awsServiceEndpoints = config.GetAwsServiceEndpoints().ToList();

        Assert.NotNull(awsServiceEndpoints);
        Assert.NotEmpty(awsServiceEndpoints);
        Assert.All(awsServiceEndpoints, endpoint => Assert.Equal(localStackHost, endpoint.Host));
    }

    [Theory, InlineData(true, "https"), InlineData(false, "http")]
    public void GetAwsServiceEndpoint_Should_Return_AwsServiceEndpoint_That_Protocol_Property_Equals_To_Https_Or_Http_If_Set_UseSsl_Property_Of_ConfigOptions_Equals_True_Or_False(
            bool useSsl, string expectedProtocol)
    {
        var config = new Config(new ConfigOptions(useSsl: useSsl));
        AwsServiceEndpoint? awsServiceEndpoint = config.GetAwsServiceEndpoint(AwsService.ApiGateway);

        Assert.NotNull(awsServiceEndpoint);
        Assert.NotNull(awsServiceEndpoint.ServiceUrl.Scheme);
        Assert.Equal(expectedProtocol, awsServiceEndpoint.ServiceUrl.Scheme);

        awsServiceEndpoint = config.GetAwsServiceEndpoint("ApiGatewayV2");

        Assert.NotNull(awsServiceEndpoint);
        Assert.NotNull(awsServiceEndpoint.ServiceUrl.Scheme);
        Assert.StartsWith(expectedProtocol, awsServiceEndpoint.ServiceUrl.Scheme, StringComparison.Ordinal);
    }

    [Theory, InlineData(true, "https"), InlineData(false, "http")]
    public void
        GetAwsServiceEndpoint_Should_Return_AwsServiceEndpoint_That_Protocol_Property_Of_Every_Item_Equals_To_Https_Or_Http_If_Set_UseSsl_Property_Of_ConfigOptions_Equals_True_Or_False(
            bool useSsl, string expectedProtocol)
    {
        var config = new Config(new ConfigOptions(useSsl: useSsl));
        IList<AwsServiceEndpoint> awsServiceEndpoints = config.GetAwsServiceEndpoints().ToList();

        Assert.NotNull(awsServiceEndpoints);
        Assert.NotEmpty(awsServiceEndpoints);
        Assert.All(awsServiceEndpoints, endpoint => Assert.Equal(expectedProtocol, endpoint.ServiceUrl.Scheme));
    }

    [Fact]
    public void GetAwsServiceEndpoint_Should_Return_AwsServiceEndpoint_That_Port_Property_Equals_To_Set_EdgePort_Property_Of_ConfigOptions()
    {
        const int edgePort = 1234;

        var config = new Config(new ConfigOptions(edgePort: edgePort));
        AwsServiceEndpoint? awsServiceEndpoint = config.GetAwsServiceEndpoint(AwsService.ApiGateway);

        Assert.NotNull(awsServiceEndpoint);
        Assert.Equal(edgePort, awsServiceEndpoint.Port);

        awsServiceEndpoint = config.GetAwsServiceEndpoint("ApiGatewayV2");

        Assert.NotNull(awsServiceEndpoint);
        Assert.Equal(edgePort, awsServiceEndpoint.Port);
    }

    [Theory,
     InlineData(false, "localhost", 1111, "http"),
     InlineData(true, "localhost", 1111, "https"),
     InlineData(false, "myHost3", 4432, "http"),
     InlineData(true, "myHost4", 2124, "https")]
    public void GetAwsServiceEndpoint_Should_Return_AwsServiceEndpoint_That_ServiceUrl_Property_Equals_To_Combination_Of_Host_Protocol_And_Port(bool useSsl, string localStackHost, int edgePort, string expectedScheme)
    {
        var config = new Config(new ConfigOptions(localStackHost, useSsl, edgePort));
        AwsServiceEndpoint? awsServiceEndpoint = config.GetAwsServiceEndpoint(AwsService.ApiGatewayV2);

        Assert.NotNull(awsServiceEndpoint);

        Uri expectedUrl = new UriBuilder(expectedScheme, localStackHost, edgePort).Uri;

        Assert.Equal(expectedUrl, awsServiceEndpoint.ServiceUrl);

        awsServiceEndpoint = config.GetAwsServiceEndpoint("ApiGatewayV2");

        Assert.NotNull(awsServiceEndpoint);
        Assert.Equal(expectedUrl, awsServiceEndpoint.ServiceUrl);
    }

    [Theory,
     InlineData(false, "localhost", 1111, "http"),
     InlineData(true, "localhost", 1111, "https"),
     InlineData(false, "myHost3", 4432, "http"),
     InlineData(true, "myHost4", 2124, "https")]
    public void GetAwsServiceEndpoint_Should_Return_AwsServiceEndpoint_That_ServiceUrl_Property_Property_Of_Every_Item_Equals_To_Combination_Of_Host_Protocol_And_Port(bool useSsl, string localStackHost, int edgePort, string expectedScheme)
    {
        var config = new Config(new ConfigOptions(localStackHost, useSsl, edgePort));

        IList<AwsServiceEndpoint> awsServiceEndpoints = config.GetAwsServiceEndpoints().ToList();

        Assert.NotNull(awsServiceEndpoints);
        Assert.NotEmpty(awsServiceEndpoints);
        Uri expectedUrl = new UriBuilder(expectedScheme, localStackHost, edgePort).Uri;
        Assert.All(awsServiceEndpoints, endpoint => Assert.Equal(expectedUrl, endpoint.ServiceUrl));
    }

    [Fact]
    public void GetAwsServiceEndpoints_Should_Return_List_Of_AwsServiceEndpoint_That_Port_Property_Of_Every_Item_Equals_To_Set_EdgePort_Property_Of_ConfigOptions()
    {
        const int edgePort = 1234;

        var config = new Config(new ConfigOptions(edgePort: edgePort));

        IList<AwsServiceEndpoint> awsServiceEndpoints = config.GetAwsServiceEndpoints().ToList();

        Assert.NotNull(awsServiceEndpoints);
        Assert.NotEmpty(awsServiceEndpoints);
        Assert.All(awsServiceEndpoints, endpoint => Assert.Equal(edgePort, endpoint.Port));
    }

    [Fact]

    public void GetConfigOptions_Should_Return_Given_ConfigOptions()
    {
        const string localStackHost = Constants.LocalStackHost;
        const bool useSsl = true;
        const int edgePort = Constants.EdgePort;

        var configOptions = new ConfigOptions(localStackHost, useSsl, edgePort);
        var config = new Config(configOptions);

        Assert.Equal(configOptions.LocalStackHost, config.GetConfigOptions().LocalStackHost);
        Assert.Equal(configOptions.UseSsl, config.GetConfigOptions().UseSsl);
        Assert.Equal(configOptions.EdgePort, config.GetConfigOptions().EdgePort);
    }
}
