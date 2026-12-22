namespace LocalStack.Client.Contracts;

/// <summary>Creates a client with a per-client configuration callback.</summary>
/// <remarks>
/// The callback runs once after endpoint resolution and before construction. It may adjust settings such as
/// timeouts and retries. Changing routing or signing scope throws <see cref="MisconfiguredClientException"/>.
/// The session reapplies S3 path style after the callback.
/// </remarks>
public interface IConfigurableSession : ISession
{
    public TClient CreateClientByImplementation<TClient>(Action<ClientConfig> configureClient) where TClient : AmazonServiceClient;

    public AmazonServiceClient CreateClientByImplementation(Type implType, Action<ClientConfig> configureClient);

    public AmazonServiceClient CreateClientByInterface<TClient>(Action<ClientConfig> configureClient) where TClient : IAmazonService;

    public AmazonServiceClient CreateClientByInterface(Type serviceInterfaceType, Action<ClientConfig> configureClient);
}
