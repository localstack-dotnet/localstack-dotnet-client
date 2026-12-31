namespace LocalStack.Client.Models;

/// <summary>The address at which the emulator serves one AWS service.</summary>
/// <param name="ServiceId">The service ID of the AWS SDK, such as <c>DynamoDB</c>.</param>
/// <param name="CliName">The name of the service in the AWS CLI, such as <c>dynamodb</c>.</param>
/// <param name="AwsService">The service in the list of this library.</param>
/// <param name="Port">The port. It is the same for every service unless an <see cref="IConfig" /> says otherwise.</param>
/// <param name="Host">The host name or address.</param>
/// <param name="ServiceUrl">Scheme, host and port as one URL. A client gets it as its <c>ServiceURL</c> when it does not use the proxy. An S3 client that uses the proxy names it in its requests, too.</param>
public record AwsServiceEndpoint(string ServiceId, string CliName, AwsService AwsService, int Port, string Host, Uri ServiceUrl)
{
    /// <summary>Returns the service ID and the URL.</summary>
    public override string ToString()
    {
        return $"{ServiceId} - {ServiceUrl}";
    }
}
