namespace LocalStack.Client.Contracts;

/// <summary>Knows the endpoint of each AWS service. A session asks it before it creates a client.</summary>
/// <remarks>Implement it to send a service to another address, or to refuse a service by throwing from <see cref="GetAwsServiceEndpoint(string)" />.</remarks>
public interface IConfig
{
    /// <summary>Returns one endpoint for each service of <see cref="AwsServiceEndpointMetadata.All" />.</summary>
    public IEnumerable<AwsServiceEndpoint> GetAwsServiceEndpoints();

    /// <summary>Returns the endpoint of a service, or null when the service is not in the list.</summary>
    /// <param name="awsService">The service.</param>
    public AwsServiceEndpoint? GetAwsServiceEndpoint(AwsService awsService);

    /// <summary>Returns the endpoint of a service, or null when the service is not in the list. A session then uses <see cref="GetConfigOptions" />.</summary>
    /// <param name="serviceId">The service ID of the AWS SDK, such as <c>DynamoDB</c>. It is matched exactly.</param>
    public AwsServiceEndpoint? GetAwsServiceEndpoint(string serviceId);

    /// <summary>Returns the options that the endpoints were made from.</summary>
    public IConfigOptions GetConfigOptions();
}
