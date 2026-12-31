namespace LocalStack.Client.Extensions.Contracts;

/// <summary>Creates the clients of an application that does not use the emulator.</summary>
public interface IAwsClientFactoryWrapper
{
    /// <summary>Creates a client as the AWS SDK's own registration does.</summary>
    /// <param name="provider">Provides the default AWS options when <paramref name="awsOptions" /> is null.</param>
    /// <param name="awsOptions">The AWS options of this client.</param>
    public AmazonServiceClient CreateServiceClient<TClient>(IServiceProvider provider, AWSOptions? awsOptions) where TClient : IAmazonService;
}
