namespace LocalStack.Client.Contracts;

public interface IConfig
{
    public IEnumerable<AwsServiceEndpoint> GetAwsServiceEndpoints();

    public AwsServiceEndpoint? GetAwsServiceEndpoint(AwsService awsService);

    public AwsServiceEndpoint? GetAwsServiceEndpoint(string serviceId);

    public IConfigOptions GetConfigOptions();
}
