namespace LocalStack.Client;

/// <summary>Creates AWS SDK clients that send their requests to the emulator.</summary>
/// <remarks>Use <see cref="SessionStandalone" /> to build one without dependency injection.</remarks>
public class Session : IConfigurableSession
{
    private readonly IConfig _config;
    private readonly ISessionOptions _sessionOptions;
    private readonly ISessionReflection _sessionReflection;

    /// <summary>Creates a session from its three parts.</summary>
    /// <param name="sessionOptions">The credentials and the region of the clients.</param>
    /// <param name="config">The endpoint of each service.</param>
    /// <param name="sessionReflection">Creates and changes the AWS SDK types.</param>
#if NET10_0_OR_GREATER
    [DynamicDependency(nameof(RegisterGeneratedClient), typeof(Session))]
    [DynamicDependency(nameof(RegisterGeneratedConfig), typeof(Session))]
#endif
    public Session(ISessionOptions sessionOptions, IConfig config, ISessionReflection sessionReflection)
    {
        _sessionOptions = sessionOptions;
        _config = config;
        _sessionReflection = sessionReflection;
    }

    /// <inheritdoc />
    public TClient CreateClientByImplementation<TClient>() where TClient : AmazonServiceClient =>
        (TClient)CreateClientByImplementation(typeof(TClient));

    /// <inheritdoc />
    public TClient CreateClientByImplementation<TClient>(Action<ClientConfig> configureClient) where TClient : AmazonServiceClient =>
        (TClient)CreateClientByImplementation(typeof(TClient), configureClient);

    /// <inheritdoc />
    public AmazonServiceClient CreateClientByImplementation(Type implType) =>
        Create(new ImplementationClientFactory(implType, _sessionReflection));

    /// <inheritdoc />
    public AmazonServiceClient CreateClientByImplementation(Type implType, Action<ClientConfig> configureClient)
    {
        ThrowIfNull(configureClient);

        return Create(new ImplementationClientFactory(implType, _sessionReflection), configureClient);
    }

    /// <inheritdoc />
    public AmazonServiceClient CreateClientByInterface<TClient>() where TClient : IAmazonService => Create(FactoryFor<TClient>());

    /// <inheritdoc />
    public AmazonServiceClient CreateClientByInterface<TClient>(Action<ClientConfig> configureClient) where TClient : IAmazonService
    {
        ThrowIfNull(configureClient);

        return Create(FactoryFor<TClient>(), configureClient);
    }

    /// <inheritdoc />
    public AmazonServiceClient CreateClientByInterface(Type serviceInterfaceType) =>
        Create(new InterfaceClientFactory(serviceInterfaceType, _sessionReflection));

    /// <inheritdoc />
    public AmazonServiceClient CreateClientByInterface(Type serviceInterfaceType, Action<ClientConfig> configureClient)
    {
        ThrowIfNull(configureClient);

        return Create(new InterfaceClientFactory(serviceInterfaceType, _sessionReflection), configureClient);
    }

    private AmazonServiceClient Create(IServiceClientFactory factory, Action<ClientConfig>? configureClient = null)
    {
        var options = _config.GetConfigOptions();
        // The setting lives on ConfigOptions only; a custom IConfigOptions keeps the default (off).
        var useServiceUrl = options is ConfigOptions { UseServiceUrl: true };

        if (!useServiceUrl && string.IsNullOrWhiteSpace(_sessionOptions.RegionName))
        {
            throw new MisconfiguredClientException(
                $"{nameof(_sessionOptions.RegionName)} must be set unless {nameof(ConfigOptions)}.{nameof(ConfigOptions.UseServiceUrl)} is true.");
        }

        var endpoint = ClientEndpoint.Find(_config, options, factory.ServiceId);
        var credentials = new SessionAWSCredentials(_sessionOptions.AwsAccessKeyId, _sessionOptions.AwsAccessKey, _sessionOptions.AwsSessionToken);

        var clientConfig = factory.CreateConfig();
        // Without a provider the SDK takes a token from the environment or the developer's sign-in, and prefers it to the credentials.
        clientConfig.AWSTokenProvider = new AWSTokenProviderChain();
        // The constructor of the client gets the session's credentials. Some code of the SDK reads them from the configuration.
        clientConfig.DefaultAWSCredentials = credentials;
        factory.ForcePathStyle(clientConfig);
        new EndpointPolicy(endpoint, options.UseSsl, useServiceUrl, _sessionOptions.RegionName).Apply(clientConfig, factory);

        if (configureClient is not null)
        {
            ClientRoute.Configure(clientConfig, configureClient);
            factory.ForcePathStyle(clientConfig);
        }

        return factory.CreateClient(credentials, clientConfig);
    }

#if NET10_0_OR_GREATER
    /// <summary>A custom helper keeps the way through its own methods.</summary>
    private IServiceClientFactory FactoryFor<TClient>() where TClient : IAmazonService =>
        _sessionReflection.GetType() == typeof(SessionReflection)
            ? new StaticClientFactory<TClient>()
            : new InterfaceClientFactory(typeof(TClient), _sessionReflection);
#else
    private InterfaceClientFactory FactoryFor<TClient>() where TClient : IAmazonService => new(typeof(TClient), _sessionReflection);
#endif

    private static void ThrowIfNull(Action<ClientConfig> configureClient)
    {
        if (configureClient is null)
        {
            throw new ArgumentNullException(nameof(configureClient));
        }
    }

#if NET10_0_OR_GREATER
    /// <summary>The generated code of a consumer calls these two by name through UnsafeAccessor, so they stay on this type.</summary>
    private static void RegisterGeneratedClient(Type type, Func<IServiceMetadata> metadata, Func<ClientConfig> config,
                                                Func<AWSCredentials, ClientConfig, AmazonServiceClient?> create) =>
        GeneratedClientRegistry.RegisterClient(type, metadata, config, create);

    private static void RegisterGeneratedConfig(Type type, Func<ClientConfig, bool, bool>? style, bool plainRegion) =>
        GeneratedClientRegistry.RegisterConfig(type, style, plainRegion);
#endif
}
