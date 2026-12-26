namespace LocalStack.Client.Contracts;

/// <summary>Creates a client with a per-client configuration callback.</summary>
/// <remarks>
/// The callback runs once after endpoint resolution and before construction. It may adjust settings such as
/// timeouts and retries. Changing routing or signing scope throws <see cref="MisconfiguredClientException"/>.
/// The session reapplies S3 path style after the callback.
/// </remarks>
public interface IConfigurableSession : ISession
{
    /// <summary>Creates a client of the given implementation type.</summary>
    /// <param name="configureClient">Changes the configuration of this client.</param>
    public TClient CreateClientByImplementation<TClient>(Action<ClientConfig> configureClient) where TClient : AmazonServiceClient;

    /// <summary>Creates a client of the given implementation type.</summary>
    /// <param name="implType">The AWS SDK service client type.</param>
    /// <param name="configureClient">Changes the configuration of this client.</param>
    public AmazonServiceClient CreateClientByImplementation(Type implType, Action<ClientConfig> configureClient);

    /// <summary>Creates the client that implements the given AWS service interface.</summary>
    /// <param name="configureClient">Changes the configuration of this client.</param>
    public AmazonServiceClient CreateClientByInterface<TClient>(Action<ClientConfig> configureClient) where TClient : IAmazonService;

    /// <summary>Creates the client that implements the given AWS service interface.</summary>
    /// <param name="serviceInterfaceType">The AWS SDK service interface type.</param>
    /// <param name="configureClient">Changes the configuration of this client.</param>
    public AmazonServiceClient CreateClientByInterface(Type serviceInterfaceType, Action<ClientConfig> configureClient);
}
