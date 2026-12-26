#if NET10_0_OR_GREATER
namespace LocalStack.Client.Clients;

/// <summary>Uses the static factory methods that AWS SDK v4 declares on each service interface: no reflection, no generated code.</summary>
internal sealed class StaticClientFactory<TClient> : IServiceClientFactory where TClient : IAmazonService
{
    private readonly ClientConfig _clientConfig = TClient.CreateDefaultClientConfig();

    public string ServiceId => _clientConfig.ServiceId;

    public ClientConfig CreateConfig() => _clientConfig;

    public ClientConfig CreateFreshConfig(ClientConfig clientConfig) => TClient.CreateDefaultClientConfig();

    public void ForcePathStyle(ClientConfig clientConfig) => S3ForcePathStyle.TrySet(clientConfig, true);

    public AmazonServiceClient CreateClient(AWSCredentials credentials, ClientConfig clientConfig)
    {
        IAmazonService client;

        try
        {
            client = TClient.CreateDefaultServiceClient(credentials, clientConfig);
        }
        catch (Exception exception)
        {
            throw new TargetInvocationException(exception);
        }

        return (AmazonServiceClient)client;
    }
}
#endif
