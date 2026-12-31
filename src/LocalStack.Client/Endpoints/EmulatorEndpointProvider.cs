using Amazon.Runtime.Endpoints;

namespace LocalStack.Client.Endpoints;

/// <summary>
/// Lets the endpoint rules of the AWS SDK resolve each request against the emulator, without a <see cref="ClientConfig.ServiceURL" />.
/// So the client keeps its region and its proxy, and S3, which asks AWS for the region of a bucket after an error, asks only for an AWS host.
/// </summary>
internal sealed class EmulatorEndpointProvider(IEndpointProvider sdk, string url) : IEndpointProvider
{
    public Endpoint ResolveEndpoint(EndpointParameters parameters)
    {
        parameters["Endpoint"] = url;
        // The rules reject both of them with a custom endpoint.
        parameters["UseFIPS"] = false;
        parameters["UseDualStack"] = false;

        return sdk.ResolveEndpoint(parameters);
    }
}
