namespace LocalStack.Client.Functional.Tests.Fixtures;

internal static class TestFixture
{
    public static ConfigurationBuilder CreateConfigureAppConfiguration(string configFile, ushort hostPort = 4566)
    {
        var builder = new ConfigurationBuilder();

        builder.SetBasePath(Directory.GetCurrentDirectory());
        builder.AddJsonFile("appsettings.json", optional: true);
        builder.AddJsonFile(configFile, optional: true);
        var keyValuePairs = new Dictionary<string, string?>(StringComparer.Ordinal) { { "LocalStack:Config:EdgePort", hostPort.ToString(CultureInfo.InvariantCulture) }, };
        builder.AddInMemoryCollection(keyValuePairs);
        builder.AddEnvironmentVariables();

        return builder;
    }

    public static IServiceCollection CreateServiceCollection(IConfiguration configuration)
    {
        var serviceCollection = new ServiceCollection();

        serviceCollection.AddLocalStack(configuration);

        return serviceCollection;
    }
}
