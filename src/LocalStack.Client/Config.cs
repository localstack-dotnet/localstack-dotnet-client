namespace LocalStack.Client;

public class Config : IConfig
{
    private readonly AwsServiceEndpointMetadata[] _serviceEndpointMetadata = AwsServiceEndpointMetadata.All;
    private readonly IEnumerable<AwsServiceEndpoint> _awsServiceEndpoints;

    private readonly IConfigOptions _configOptions;

    public Config() : this(new ConfigOptions())
    {
    }

    public Config(IConfigOptions configOptions)
    {
        if (configOptions == null)
        {
            throw new ArgumentNullException(nameof(configOptions));
        }

        var localStackHost = configOptions.LocalStackHost;
        var protocol = configOptions.UseSsl ? "https" : "http";
        var edgePort = configOptions.EdgePort;

        _awsServiceEndpoints = _serviceEndpointMetadata.Select(metadata =>
        {
            var serviceUrl = metadata.GetServiceUrl(protocol, localStackHost, edgePort);

            return new AwsServiceEndpoint(metadata.ServiceId, metadata.CliName, metadata.Enum, edgePort, localStackHost, serviceUrl);
        });

        _configOptions = configOptions;
    }

    public IEnumerable<AwsServiceEndpoint> GetAwsServiceEndpoints()
    {
        return _awsServiceEndpoints;
    }

    public AwsServiceEndpoint? GetAwsServiceEndpoint(AwsService awsService)
    {
        return _awsServiceEndpoints.SingleOrDefault(endpoint => endpoint.AwsService == awsService);
    }

    public AwsServiceEndpoint? GetAwsServiceEndpoint(string serviceId)
    {
        return _awsServiceEndpoints.SingleOrDefault(endpoint => string.Equals(endpoint.ServiceId, serviceId, StringComparison.Ordinal));
    }

    public IConfigOptions GetConfigOptions() => _configOptions;
}
