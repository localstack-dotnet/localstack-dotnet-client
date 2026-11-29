namespace LocalStack.Client.Functional.Tests.Fixtures;

internal static class TestFixture
{
    public static ConfigurationBuilder CreateConfigureAppConfiguration(string configFile, Uri hostEndpoint, bool useServiceUrl = false)
    {
        var builder = new ConfigurationBuilder();

        builder.SetBasePath(Directory.GetCurrentDirectory());
        builder.AddJsonFile("appsettings.json", optional: true);
        builder.AddJsonFile(configFile, optional: true);
        builder.AddEnvironmentVariables();
        var keyValuePairs = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["LocalStack:UseLocalStack"] = "true",
            ["LocalStack:Config:LocalStackHost"] = hostEndpoint.Host,
            ["LocalStack:Config:EdgePort"] = hostEndpoint.Port.ToString(CultureInfo.InvariantCulture),
            ["LocalStack:Config:UseSsl"] = string.Equals(hostEndpoint.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal).ToString(CultureInfo.InvariantCulture),
            ["LocalStack:Config:UseLegacyPorts"] = "false",
            ["LocalStack:Config:UseServiceUrl"] = useServiceUrl.ToString(CultureInfo.InvariantCulture),
            ["LocalStack:Session:AwsAccessKeyId"] = "my-AwsAccessKeyId",
            ["LocalStack:Session:AwsAccessKey"] = "my-AwsAccessKey",
            ["LocalStack:Session:AwsSessionToken"] = "my-AwsSessionToken",
            ["LocalStack:Session:RegionName"] = "eu-central-1",
        };
        builder.AddInMemoryCollection(keyValuePairs);

        return builder;
    }

    public static IServiceCollection CreateServiceCollection(IConfiguration configuration)
    {
        var serviceCollection = new ServiceCollection();

        serviceCollection.AddLocalStack(configuration);

        return serviceCollection;
    }
}
