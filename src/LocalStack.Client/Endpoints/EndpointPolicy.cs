#if !NETFRAMEWORK
using System.Net;

#endif
namespace LocalStack.Client.Endpoints;

/// <summary>
/// Decides where a client sends its requests: an AWS-standard endpoint wins, then the configured service URL when a setting asks for it
/// or the client accepts no region, then the configured emulator through the HTTP proxy.
/// </summary>
/// <remarks>
/// The order of the statements is the SDK's, not a choice. Setting the region clears a preset <see cref="ClientConfig.ServiceURL" />, and
/// the first read of <see cref="ClientConfig.ServiceURL" /> after it makes the SDK resolve its standard endpoint settings.
/// </remarks>
internal sealed class EndpointPolicy(ClientEndpoint endpoint, bool useSsl, bool useServiceUrl, string? regionName)
{
    internal void Apply(ClientConfig clientConfig, IServiceClientFactory factory)
    {
        clientConfig.UseHttp = !useSsl;
        var region = SetRegion(clientConfig);
        var standardEndpoint = clientConfig.ServiceURL;

        if (!string.IsNullOrEmpty(standardEndpoint))
        {
            if (RejectsRegion())
            {
                // The setter clears the region that this client cannot have.
                clientConfig.ServiceURL = standardEndpoint;
            }

            CompleteExplicitEndpoint(clientConfig, region);
        }
        else if (useServiceUrl || useSsl || RejectsRegion())
        {
            clientConfig.ServiceURL = endpoint.ServiceUrl.AbsoluteUri;
            CompleteExplicitEndpoint(clientConfig, region);
#if !NETFRAMEWORK
            // A proxy without an address: the requests go directly, whatever the default proxy of the machine is. The SDK for
            // .NET Framework keeps only the host and the port of a proxy, so it cannot take this one.
            clientConfig.SetWebProxy(new WebProxy());
#endif
        }
        else
        {
            if (standardEndpoint is not null)
            {
                // An empty AWS_ENDPOINT_URL gives an empty ServiceURL, which the SDK's rules reject. Setting the region again clears it.
                // There is a region here: the session refuses a blank one unless UseServiceUrl is on.
                clientConfig.RegionEndpoint = region;
            }

            // Only here, because ProxyHost and ProxyPort cannot be undone on every target.
            clientConfig.ProxyHost = endpoint.Host;
            clientConfig.ProxyPort = endpoint.Port;

            if (S3BucketRegion.IsS3(clientConfig))
            {
                clientConfig.EndpointProvider = new EmulatorEndpointProvider(clientConfig.EndpointProvider, endpoint.ServiceUrl.AbsoluteUri);
            }
        }

        bool RejectsRegion() =>
            region is not null && RegionEndpointRejection.Rejects(clientConfig, () => factory.CreateFreshConfig(clientConfig.GetType()), region);
    }

    private RegionEndpoint? SetRegion(ClientConfig clientConfig)
    {
        if (string.IsNullOrWhiteSpace(regionName))
        {
            // Stops a later read of RegionEndpoint from probing a default region, which would drop the endpoint.
            clientConfig.ServiceURL = null;

            return null;
        }

        clientConfig.RegionEndpoint = RegionEndpoint.GetBySystemName(regionName);

        // The setter maps a fips- name to its base region, and every mode signs for that one.
        return clientConfig.RegionEndpoint;
    }

    private static void CompleteExplicitEndpoint(ClientConfig clientConfig, RegionEndpoint? region)
    {
        if (region is not null)
        {
            clientConfig.AuthenticationRegion = region.SystemName;
        }

        // S3 takes the bucket region from the endpoint host or the environment; the handler gives it the signing region, which
        // SetClientRegion can set later when RegionName is blank.
        S3BucketRegion.Track(clientConfig);

        // A host prefix would change the configured host, and AWS's endpoint rules reject FIPS or dual-stack with a custom endpoint.
        clientConfig.DisableHostPrefixInjection = true;
        clientConfig.UseFIPSEndpoint = false;
        clientConfig.UseDualstackEndpoint = false;
    }
}
