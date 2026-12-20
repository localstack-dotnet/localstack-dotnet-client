namespace LocalStack.Client.Contracts;

/// <summary>Creates a client with a per-client configuration callback.</summary>
/// <remarks>
/// The callback runs once after endpoint resolution and before construction. It may adjust settings such as
/// timeouts and retries. Changing routing or signing scope throws <see cref="MisconfiguredClientException"/>.
/// The session reapplies S3 path style after the callback.
/// </remarks>
public interface IConfigurableSession : ISession
{
    TClient CreateClientByImplementation<TClient>(Action<ClientConfig> configureClient) where TClient : AmazonServiceClient;

    AmazonServiceClient CreateClientByImplementation(Type implType, Action<ClientConfig> configureClient);

    AmazonServiceClient CreateClientByInterface<TClient>(Action<ClientConfig> configureClient) where TClient : IAmazonService;

    AmazonServiceClient CreateClientByInterface(Type serviceInterfaceType, Action<ClientConfig> configureClient);
}
