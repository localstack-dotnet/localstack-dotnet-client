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

        Assert.Equal(AwsServiceEndpointMetadata.All.Select(metadata => metadata.Enum), config.GetAwsServiceEndpoints().Select(endpoint => endpoint.AwsService));
        Assert.All(config.GetAwsServiceEndpoints(), endpoint =>
        {
            Assert.Equal(endpoint, config.GetAwsServiceEndpoint(endpoint.AwsService));
            Assert.Equal(host, endpoint.Host);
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
}
