namespace LocalStack.Client;

/// <summary>Gives every service of the list the same host, scheme and edge port.</summary>
public class Config : IConfig
{
    private readonly AwsServiceEndpointMetadata[] _serviceEndpointMetadata = AwsServiceEndpointMetadata.All;
    private readonly IEnumerable<AwsServiceEndpoint> _awsServiceEndpoints;

    private readonly IConfigOptions _configOptions;

    /// <summary>Uses the defaults of <see cref="ConfigOptions" />.</summary>
    public Config() : this(new ConfigOptions())
    {
    }

    /// <summary>Uses the given host, scheme and port.</summary>
    /// <param name="configOptions">The address of the emulator.</param>
    public Config(IConfigOptions configOptions)
    {
        if (configOptions == null)
        {
            throw new ArgumentNullException(nameof(configOptions));
        }

        string localStackHost = configOptions.LocalStackHost;
        string protocol = configOptions.UseSsl ? "https" : "http";
        int edgePort = configOptions.EdgePort;

        _awsServiceEndpoints = _serviceEndpointMetadata.Select(metadata =>
        {
            Uri serviceUrl = metadata.GetServiceUrl(protocol, localStackHost, edgePort);

            return new AwsServiceEndpoint(metadata.ServiceId, metadata.CliName, metadata.Enum, edgePort, localStackHost, serviceUrl);
        });

        _configOptions = configOptions;
    }

    /// <inheritdoc />
    public IEnumerable<AwsServiceEndpoint> GetAwsServiceEndpoints()
    {
        return _awsServiceEndpoints;
    }

    /// <inheritdoc />
    public AwsServiceEndpoint? GetAwsServiceEndpoint(AwsService awsService)
    {
        return _awsServiceEndpoints.SingleOrDefault(endpoint => endpoint.AwsService == awsService);
    }

    /// <inheritdoc />
    public AwsServiceEndpoint? GetAwsServiceEndpoint(string serviceId)
    {
        return _awsServiceEndpoints.SingleOrDefault(endpoint => string.Equals(endpoint.ServiceId, serviceId, StringComparison.Ordinal));
    }

    /// <inheritdoc />
    public IConfigOptions GetConfigOptions() => _configOptions;
}
