namespace LocalStack.Client.Endpoints;

/// <summary>The emulator address that the configuration gives one service.</summary>
internal sealed record ClientEndpoint(string Host, int Port, Uri ServiceUrl)
{
    /// <summary>Asks the configuration first. A service that it does not know gets the configured emulator, which says itself what it does not support.</summary>
    internal static ClientEndpoint Find(IConfig config, IConfigOptions options, string serviceId)
    {
        AwsServiceEndpoint? known = config.GetAwsServiceEndpoint(serviceId);

        if (known is not null)
        {
            return new ClientEndpoint(known.Host, known.Port, known.ServiceUrl);
        }

        string scheme = options.UseSsl ? "https" : "http";
        Uri serviceUrl = AwsServiceEndpointMetadata.CreateServiceUrl(scheme, options.LocalStackHost, options.EdgePort);

        return new ClientEndpoint(options.LocalStackHost, options.EdgePort, serviceUrl);
    }
}
