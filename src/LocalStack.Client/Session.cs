#if NET10_0_OR_GREATER
using System.Runtime.CompilerServices;
#endif

namespace LocalStack.Client;

public class Session : IConfigurableSession
{
#if NET10_0_OR_GREATER
    // SetClientRegion receives a client instance, so it needs to recover the factory of the interface used at creation.
    private static readonly ConditionalWeakTable<ClientConfig, Func<ClientConfig>> StaticConfigFactories = new();
#endif
    private readonly IConfig _config;
    private readonly ISessionOptions _sessionOptions;
    private readonly ISessionReflection _sessionReflection;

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

    public TClient CreateClientByImplementation<TClient>() where TClient : AmazonServiceClient
    {
        Type clientType = typeof(TClient);

        return (TClient)CreateClientByImplementation(clientType);
    }

    public TClient CreateClientByImplementation<TClient>(Action<ClientConfig> configureClient) where TClient : AmazonServiceClient =>
        (TClient)CreateClientByImplementation(typeof(TClient), configureClient);

    public AmazonServiceClient CreateClientByImplementation(Type implType, Action<ClientConfig> configureClient) =>
        CreateClientByImplementationCore(implType, configureClient ?? throw new ArgumentNullException(nameof(configureClient)));

    public AmazonServiceClient CreateClientByImplementation(Type implType) => CreateClientByImplementationCore(implType, null);

    private AmazonServiceClient CreateClientByImplementationCore(Type implType, Action<ClientConfig>? configureClient)
    {
        IConfigOptions configOptions = _config.GetConfigOptions();
        bool useServiceUrl = UsesServiceUrl(configOptions);
        ValidateRegionName(useServiceUrl);

        IServiceMetadata serviceMetadata = _sessionReflection.ExtractServiceMetadata(implType);
        (string Host, int Port, Uri ServiceUrl) endpoint = FindEndpoint(serviceMetadata.ServiceId, configOptions);

        AWSCredentials awsCredentials = new SessionAWSCredentials(_sessionOptions.AwsAccessKeyId, _sessionOptions.AwsAccessKey, _sessionOptions.AwsSessionToken);
        ClientConfig clientConfig = _sessionReflection.CreateClientConfig(implType);

        _sessionReflection.SetForcePathStyle(clientConfig);
#if NET10_0_OR_GREATER
        ApplyEndpoint(clientConfig, endpoint, configOptions.UseSsl, _sessionOptions.RegionName, useServiceUrl, () => CreateFreshConfig(implType, clientConfig));
#else
        ApplyEndpoint(clientConfig, endpoint, configOptions.UseSsl, _sessionOptions.RegionName, useServiceUrl, () => CreateLegacyConfig(clientConfig.GetType()));
#endif

#if NET10_0_OR_GREATER
        if (implType == null)
        {
            throw new ArgumentNullException(nameof(implType));
        }
#endif

        ConfigureBeforeConstruction(clientConfig, configureClient);
        return CreateImplementation(implType, awsCredentials, clientConfig);
    }

    public AmazonServiceClient CreateClientByInterface<TClient>() where TClient : IAmazonService =>
        CreateClientByInterfaceCore<TClient>(useServiceUrlForCall: false, null);

    public AmazonServiceClient CreateClientByInterface<TClient>(Action<ClientConfig> configureClient) where TClient : IAmazonService =>
        CreateClientByInterfaceCore<TClient>(useServiceUrlForCall: false, configureClient ?? throw new ArgumentNullException(nameof(configureClient)));

    public AmazonServiceClient CreateClientByInterface(Type serviceInterfaceType) =>
        CreateClientByInterfaceCore(serviceInterfaceType, useServiceUrlForCall: false, null);

    public AmazonServiceClient CreateClientByInterface(Type serviceInterfaceType, Action<ClientConfig> configureClient) =>
        CreateClientByInterfaceCore(serviceInterfaceType, useServiceUrlForCall: false, configureClient ?? throw new ArgumentNullException(nameof(configureClient)));

    AmazonServiceClient ISession.CreateClientByInterface<TClient>(bool useServiceUrl) =>
        CreateClientByInterfaceCore<TClient>(useServiceUrlForCall: useServiceUrl, null);

    private AmazonServiceClient CreateClientByInterfaceCore<TClient>(bool useServiceUrlForCall, Action<ClientConfig>? configureClient) where TClient : IAmazonService
    {
#if NET10_0_OR_GREATER
        if (_sessionReflection.GetType() == typeof(SessionReflection))
        {
            return CreateClientByStaticFactory<TClient>(useServiceUrlForCall, configureClient);
        }
#endif
        Type serviceInterfaceType = typeof(TClient);

        return CreateClientByInterfaceCore(serviceInterfaceType, useServiceUrlForCall, configureClient);
    }

    private AmazonServiceClient CreateClientByInterfaceCore(Type serviceInterfaceType, bool useServiceUrlForCall, Action<ClientConfig>? configureClient)
    {
        if (serviceInterfaceType == null)
        {
            throw new ArgumentNullException(nameof(serviceInterfaceType));
        }

        var clientTypeName = $"{serviceInterfaceType.Namespace}.{serviceInterfaceType.Name.Substring(1)}Client";
        Type? clientType = FindClientType(serviceInterfaceType.Assembly, clientTypeName);

        if (clientType == null)
        {
            throw new AmazonClientException($"Failed to find service client {clientTypeName} which implements {serviceInterfaceType.FullName}.");
        }

        IConfigOptions configOptions = _config.GetConfigOptions();
        bool useServiceUrl = UsesServiceUrl(configOptions) || useServiceUrlForCall;
        ValidateRegionName(useServiceUrl);

        IServiceMetadata serviceMetadata = _sessionReflection.ExtractServiceMetadata(clientType);

        (string Host, int Port, Uri ServiceUrl) endpoint = FindEndpoint(serviceMetadata.ServiceId, configOptions);

        AWSCredentials awsCredentials = new SessionAWSCredentials(_sessionOptions.AwsAccessKeyId, _sessionOptions.AwsAccessKey, _sessionOptions.AwsSessionToken);

        ClientConfig clientConfig = _sessionReflection.CreateClientConfig(clientType);

        _sessionReflection.SetForcePathStyle(clientConfig);
#if NET10_0_OR_GREATER
        ApplyEndpoint(clientConfig, endpoint, configOptions.UseSsl, _sessionOptions.RegionName, useServiceUrl, () => CreateFreshConfig(clientType, clientConfig));
#else
        ApplyEndpoint(clientConfig, endpoint, configOptions.UseSsl, _sessionOptions.RegionName, useServiceUrl, () => CreateLegacyConfig(clientConfig.GetType()));
#endif

        ConfigureBeforeConstruction(clientConfig, configureClient);
        AmazonServiceClient? client = CreateInterface(clientType, awsCredentials, clientConfig);

        if (client == null)
        {
            var message = $"Service client {clientTypeName} missing a constructor with parameters AWSCredentials and {clientConfig.GetType().FullName}.";

            throw new AmazonClientException(message);
        }

        return client;
    }

    private void ConfigureBeforeConstruction(ClientConfig config, Action<ClientConfig>? configureClient)
    {
        if (configureClient is not null)
        {
            ClientRoute.Configure(config, configureClient);
            _sessionReflection.SetForcePathStyle(config);
        }
    }

#if NET10_0_OR_GREATER
    private AmazonServiceClient CreateClientByStaticFactory<TClient>(bool useServiceUrlForCall, Action<ClientConfig>? configureClient) where TClient : IAmazonService
    {
        IConfigOptions configOptions = _config.GetConfigOptions();
        bool useServiceUrl = UsesServiceUrl(configOptions) || useServiceUrlForCall;
        ValidateRegionName(useServiceUrl);

        Func<ClientConfig> createConfig = TClient.CreateDefaultClientConfig;
        ClientConfig clientConfig = createConfig();
        (string Host, int Port, Uri ServiceUrl) endpoint = FindEndpoint(clientConfig.ServiceId, configOptions);
        AWSCredentials awsCredentials = new SessionAWSCredentials(_sessionOptions.AwsAccessKeyId, _sessionOptions.AwsAccessKey, _sessionOptions.AwsSessionToken);

        S3ForcePathStyle.TrySet(clientConfig, true);
        ApplyEndpoint(clientConfig, endpoint, configOptions.UseSsl, _sessionOptions.RegionName, useServiceUrl, createConfig);
        if (configureClient is not null)
        {
            ClientRoute.Configure(clientConfig, configureClient);
            S3ForcePathStyle.TrySet(clientConfig, true);
        }

        IAmazonService client;
        try
        {
            client = TClient.CreateDefaultServiceClient(awsCredentials, clientConfig);
        }
        catch (Exception exception)
        {
            throw new TargetInvocationException(exception);
        }

        StaticConfigFactories.AddOrUpdate(clientConfig, createConfig);
        return (AmazonServiceClient)client;
    }
#endif

    // The setting lives on ConfigOptions only; a custom IConfigOptions keeps the default (off).
    private static bool UsesServiceUrl(IConfigOptions configOptions) => configOptions is ConfigOptions { UseServiceUrl: true };

    private void ValidateRegionName(bool useServiceUrl)
    {
        if (!useServiceUrl && string.IsNullOrWhiteSpace(_sessionOptions.RegionName))
        {
            throw new MisconfiguredClientException(
                $"{nameof(_sessionOptions.RegionName)} must be set unless {nameof(ConfigOptions)}.{nameof(ConfigOptions.UseServiceUrl)} is true.");
        }
    }

    /// <summary>
    /// The endpoint that the configuration gives the service. A service that it does not know gets the configured emulator: the
    /// emulator says what it does not support.
    /// </summary>
    private (string Host, int Port, Uri ServiceUrl) FindEndpoint(string serviceId, IConfigOptions configOptions)
    {
        if (_config.GetAwsServiceEndpoint(serviceId) is { } endpoint)
        {
            return (endpoint.Host, endpoint.Port, endpoint.ServiceUrl);
        }

        Uri serviceUrl = AwsServiceEndpointMetadata.CreateServiceUrl(configOptions.UseSsl ? "https" : "http", configOptions.LocalStackHost, configOptions.EdgePort);

        return (configOptions.LocalStackHost, configOptions.EdgePort, serviceUrl);
    }

    /// <summary>
    /// Applies the endpoint precedence every creation path shares (ADR 0005): an AWS-standard endpoint wins, then the
    /// configured service URL when <c>UseServiceUrl</c> or <c>UseSsl</c> is on or the client rejects
    /// <see cref="ClientConfig.RegionEndpoint" />, then the configured endpoint through the HTTP proxy. An explicit
    /// endpoint signs for the region the <see cref="ClientConfig.RegionEndpoint" /> setter kept: the base region of a fips pseudo name.
    /// </summary>
    /// <remarks>
    /// The SDK dictates the order. Both setters clear a preset <see cref="ClientConfig.ServiceURL" />: setting
    /// <see cref="ClientConfig.RegionEndpoint" /> also fixes the region, and setting <c>ServiceURL = null</c> stops a later
    /// <c>RegionEndpoint</c> read from probing a default region and dropping the endpoint. The first <c>ServiceURL</c> read
    /// then resolves the SDK's standard endpoint settings. The proxy is set only when used, because its setters cannot be
    /// undone on every target.
    /// </remarks>
    private static void ApplyEndpoint(ClientConfig clientConfig, (string Host, int Port, Uri ServiceUrl) endpoint, bool useSsl, string? regionName, bool useServiceUrl,
                                      Func<ClientConfig?> createFreshConfig)
    {
        clientConfig.UseHttp = !useSsl;
        RegionEndpoint? region = null;
        if (regionName is { } name && !string.IsNullOrWhiteSpace(name))
        {
            clientConfig.RegionEndpoint = RegionEndpoint.GetBySystemName(name);
            // The setter maps a fips- pseudo region to its base region; every mode signs for that one.
            region = clientConfig.RegionEndpoint;
        }
        else
        {
            clientConfig.ServiceURL = null;
        }

        string? configured = clientConfig.ServiceURL;
        if (!string.IsNullOrEmpty(configured))
        {
            // The AWS-standard endpoint wins. A client that rejects a region gets it through the setter, which clears RegionEndpoint.
            if (region is not null && RegionEndpointRejection.Rejects(clientConfig, createFreshConfig, region))
            {
                clientConfig.ServiceURL = configured;
            }
        }
        else if (useServiceUrl || useSsl || (region is not null && RegionEndpointRejection.Rejects(clientConfig, createFreshConfig, region)))
        {
            // The SDK clears RegionEndpoint when this setter runs.
            clientConfig.ServiceURL = endpoint.ServiceUrl.AbsoluteUri;
        }
        else
        {
            // An empty AWS_ENDPOINT_URL or AWS_ENDPOINT_URL_<SERVICE> resolves to an empty ServiceURL, which the SDK's
            // endpoint rules reject; setting the region again clears it.
            if (configured is not null && region is not null)
            {
                clientConfig.RegionEndpoint = region;
            }

            clientConfig.ProxyHost = endpoint.Host;
            clientConfig.ProxyPort = endpoint.Port;
            return;
        }

        // Every configuration that reaches this point has an explicit endpoint.
        if (region is not null)
        {
            clientConfig.AuthenticationRegion = region.SystemName;
            // S3 takes the bucket region from the endpoint host or the environment instead; the handler gives it this one (ADR 0005).
            S3BucketRegion.Track(clientConfig);
        }

        // A host prefix would change the configured host, and AWS's endpoint rules reject FIPS or dual-stack with a custom endpoint.
        clientConfig.DisableHostPrefixInjection = true;
        clientConfig.UseFIPSEndpoint = false;
        clientConfig.UseDualstackEndpoint = false;
    }

#if NET10_0_OR_GREATER
    // Obtain a configuration of the live one's type without calling the injected helper again.
    internal static ClientConfig? CreateFreshConfig(Type clientType, ClientConfig liveConfig)
    {
        if (StaticConfigFactories.TryGetValue(liveConfig, out Func<ClientConfig>? createConfig))
        {
            return createConfig();
        }

        if (GeneratedClientRegistry.TryGetClient(clientType, out GeneratedClientRegistry.ClientEntry? entry))
        {
            ClientConfig fresh = entry.CreateConfig();
            if (fresh.GetType() == liveConfig.GetType())
            {
                return fresh;
            }
        }

        return ReflectionFallback.IsSupported ? CreateLegacyConfig(liveConfig.GetType()) : null;
    }

#endif
#if NET10_0_OR_GREATER
    [RequiresUnreferencedCode("Dynamically loaded configurations require their original constructors.")]
#endif
    internal static ClientConfig? CreateLegacyConfig(Type configType) => Activator.CreateInstance(configType) as ClientConfig;

    private static Type? FindClientType(Assembly assembly, string name)
    {
#if NET10_0_OR_GREATER
        Type? generated = GeneratedClientRegistry.FindClient(assembly, name);
        if (generated != null)
        {
            return generated;
        }
        if (ReflectionFallback.IsSupported)
        {
            return FindLegacyClientType(assembly, name);
        }

        return null;
#else
        return FindLegacyClientType(assembly, name);
#endif
    }

    private static AmazonServiceClient? CreateInterface(Type type, AWSCredentials credentials, ClientConfig config)
    {
#if NET10_0_OR_GREATER
        if (GeneratedClientRegistry.TryGetClient(type, out GeneratedClientRegistry.ClientEntry? entry))
        {
            return CreateGenerated(entry, credentials, config);
        }

        if (ReflectionFallback.IsSupported)
        {
            return CreateLegacyInterface(type, credentials, config);
        }
        else
        {
            return null;
        }
#else
        return CreateLegacyInterface(type, credentials, config);
#endif
    }

    private static AmazonServiceClient CreateImplementation(Type type, AWSCredentials credentials, ClientConfig config)
    {
#if NET10_0_OR_GREATER
        if (GeneratedClientRegistry.TryGetClient(type, out GeneratedClientRegistry.ClientEntry? entry))
        {
            return CreateGenerated(entry, credentials, config)
                ?? throw new MissingMethodException($"Constructor on type '{type.FullName}' not found.");
        }

        if (ReflectionFallback.IsSupported)
        {
            return CreateLegacyImplementation(type, credentials, config);
        }
        else
        {
            throw new NotSupportedException($"Client type {type} was not present when the application was compiled.");
        }
#else
        return CreateLegacyImplementation(type, credentials, config);
#endif
    }

#if NET10_0_OR_GREATER
    [RequiresUnreferencedCode("Dynamically loaded client types require their original reflection metadata.")]
#endif
    private static Type? FindLegacyClientType(Assembly assembly, string name) => assembly.GetType(name);

#if NET10_0_OR_GREATER
    [RequiresUnreferencedCode("Dynamically loaded client constructors require their original reflection metadata.")]
#endif
    private static AmazonServiceClient? CreateLegacyInterface(Type type, AWSCredentials credentials, ClientConfig config) =>
        (AmazonServiceClient?)type.GetConstructor(new[] { typeof(AWSCredentials), config.GetType() })?.Invoke(new object[] { credentials, config });

#if NET10_0_OR_GREATER
    private static AmazonServiceClient? CreateGenerated(GeneratedClientRegistry.ClientEntry entry, AWSCredentials credentials, ClientConfig config)
    {
        try
        {
            return entry.Create(credentials, config);
        }
        catch (Exception exception)
        {
            throw new TargetInvocationException(exception);
        }
    }

    [RequiresUnreferencedCode("Dynamically loaded client constructors require their original reflection metadata.")]
#endif
    private static AmazonServiceClient CreateLegacyImplementation(Type type, AWSCredentials credentials, ClientConfig config) =>
        (AmazonServiceClient)Activator.CreateInstance(type, credentials, config)!;

#if NET10_0_OR_GREATER
    // The generated caller uses UnsafeAccessor. Only delegates cross this boundary: no DAM
    // requirements are imposed on an accessor signature or on existing consumer Type APIs.
    private static void RegisterGeneratedClient(Type type, Func<IServiceMetadata> metadata, Func<ClientConfig> config,
                                                Func<AWSCredentials, ClientConfig, AmazonServiceClient?> create) =>
        GeneratedClientRegistry.RegisterClient(type, metadata, config, create);

    private static void RegisterGeneratedConfig(Type type, Func<ClientConfig, bool, bool>? style, bool plainRegion) =>
        GeneratedClientRegistry.RegisterConfig(type, style, plainRegion);
#endif
}
