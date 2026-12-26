namespace LocalStack.Client.Extensions;

/// <summary>Registers AWS service clients that go to the emulator or to AWS, as the configuration says.</summary>
public static partial class ServiceCollectionExtensions
{
    private const string LocalStackSectionName = "LocalStack";

    /// <summary>Reads the <c>LocalStack</c> section and registers what the clients need.</summary>
    /// <param name="collection">The collection to add to.</param>
    /// <param name="configuration">The configuration that holds the <c>LocalStack</c> section.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddLocalStack(this IServiceCollection collection, IConfiguration configuration)
    {
        collection.Configure<LocalStackOptions>(options => LocalStackOptionsBinder.Bind(configuration.GetSection(LocalStackSectionName), options));

        collection.Configure<SessionOptions>(options => LocalStackOptionsBinder.Bind(configuration.GetSection(LocalStackSectionName)
                                                                                               .GetSection(nameof(LocalStackOptions.Session)), options));

        collection.Configure<ConfigOptions>(options => LocalStackOptionsBinder.Bind(configuration.GetSection(LocalStackSectionName)
                                                                                              .GetSection(nameof(LocalStackOptions.Config)), options));

        return collection.AddLocalStackServices();
    }

    /// <summary>
    /// Adds the AWSOptions object to the dependency injection framework providing information
    /// that will be used to construct Amazon service clients.
    /// </summary>
    /// <param name="collection"></param>
    /// <param name="options">The default AWS options used to construct AWS service clients with.</param>
    /// <returns>Returns back the IServiceCollection to continue the fluent system of IServiceCollection.</returns>
    public static IServiceCollection AddDefaultAwsOptions(this IServiceCollection collection, AWSOptions options)
    {
        collection.AddDefaultAWSOptions(options);

        return collection;
    }

    /// <summary>
    /// Adds the Amazon service client to the dependency injection framework. The Amazon service client is not
    /// created until it is requested. If the ServiceLifetime property is set to Singleton, the default, then the same
    /// instance will be reused for the lifetime of the process and the object should not be disposed.
    /// </summary>
    /// <typeparam name="TService">The AWS service interface, like IAmazonS3.</typeparam>
    /// <param name="collection"></param>
    /// <param name="lifetime">The lifetime of the service client created. The default is Singleton.</param>
    /// <returns>Returns back the IServiceCollection to continue the fluent system of IServiceCollection.</returns>
    public static IServiceCollection AddAwsService<TService>(this IServiceCollection collection, ServiceLifetime lifetime = ServiceLifetime.Singleton) where TService : IAmazonService
    {
        return AddAwsService<TService>(collection, options: null, lifetime);
    }

    /// <summary>
    /// Adds the Amazon service client to the dependency injection framework. The Amazon service client is not
    /// created until it is requested. If the ServiceLifetime property is set to Singleton, the default, then the same
    /// instance will be reused for the lifetime of the process and the object should not be disposed.
    /// </summary>
    /// <typeparam name="TService">The AWS service interface, like IAmazonS3.</typeparam>
    /// <param name="collection"></param>
    /// <param name="options">The AWS options used to create the service client overriding the default AWS options added using AddDefaultAWSOptions.</param>
    /// <param name="lifetime">The lifetime of the service client created. The default is Singleton.</param>
    /// <returns>Returns back the IServiceCollection to continue the fluent system of IServiceCollection.</returns>
    public static IServiceCollection AddAwsService<TService>(this IServiceCollection collection, AWSOptions? options,
                                                             ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService
    {
        return Register(collection, GetServiceFactoryDescriptor<TService>(options, lifetime), tryAdd: false);
    }

    /// <summary>
    /// Adds the Amazon service client to the dependency injection framework. The Amazon service client is not
    /// created until it is requested. If the ServiceLifetime property is set to Singleton, the default, then the same
    /// instance will be reused for the lifetime of the process and the object should not be disposed.
    /// </summary>
    /// <typeparam name="TService">The AWS service interface, like IAmazonS3.</typeparam>
    /// <param name="collection"></param>
    /// <param name="lifetime">The lifetime of the service client created. The default is Singleton.</param>
    /// <returns>Returns back the IServiceCollection to continue the fluent system of IServiceCollection.</returns>
    public static IServiceCollection AddAWSServiceLocalStack<TService>(this IServiceCollection collection, ServiceLifetime lifetime = ServiceLifetime.Singleton) where TService : IAmazonService
    {
        return AddAWSServiceLocalStack<TService>(collection, null, lifetime);
    }

    /// <summary>
    /// Adds the Amazon service client to the dependency injection framework. The Amazon service client is not
    /// created until it is requested. If the ServiceLifetime property is set to Singleton, the default, then the same
    /// instance will be reused for the lifetime of the process and the object should not be disposed.
    /// </summary>
    /// <typeparam name="TService">The AWS service interface, like IAmazonS3.</typeparam>
    /// <param name="collection"></param>
    /// <param name="options">The AWS options used to create the service client overriding the default AWS options added using AddDefaultAWSOptions.</param>
    /// <param name="lifetime">The lifetime of the service client created. The default is Singleton.</param>
    /// <returns>Returns back the IServiceCollection to continue the fluent system of IServiceCollection.</returns>
    public static IServiceCollection AddAWSServiceLocalStack<TService>(this IServiceCollection collection, AWSOptions? options,
                                                                       ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService
    {
        return AddAwsService<TService>(collection, options, lifetime);
    }

    /// <summary>
    /// Adds the Amazon service client to the dependency injection framework if the service type hasn't already been registered.
    /// The Amazon service client is not created until it is requested. If the ServiceLifetime property is set to Singleton,
    /// the default, then the same instance will be reused for the lifetime of the process and the object should not be disposed.
    /// </summary>
    /// <typeparam name="TService">The AWS service interface, like IAmazonS3.</typeparam>
    /// <param name="collection"></param>
    /// <param name="lifetime">The lifetime of the service client created. The default is Singleton.</param>
    /// <returns>Returns back the IServiceCollection to continue the fluent system of IServiceCollection.</returns>
    public static IServiceCollection TryAddAwsService<TService>(this IServiceCollection collection, ServiceLifetime lifetime = ServiceLifetime.Singleton) where TService : IAmazonService
    {
        return TryAddAwsService<TService>(collection, options: null, lifetime);
    }

    /// <summary>
    /// Adds the Amazon service client to the dependency injection framework if the service type hasn't already been registered.
    /// The Amazon service client is not created until it is requested. If the ServiceLifetime property is set to Singleton,
    /// the default, then the same instance will be reused for the lifetime of the process and the object should not be disposed.
    /// </summary>
    /// <typeparam name="TService">The AWS service interface, like IAmazonS3.</typeparam>
    /// <param name="collection"></param>
    /// <param name="options">The AWS options used to create the service client overriding the default AWS options added using AddDefaultAWSOptions.</param>
    /// <param name="lifetime">The lifetime of the service client created. The default is Singleton.</param>
    /// <returns>Returns back the IServiceCollection to continue the fluent system of IServiceCollection.</returns>
    public static IServiceCollection TryAddAwsService<TService>(this IServiceCollection collection, AWSOptions? options,
                                                                ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService
    {
        ServiceDescriptor descriptor = GetServiceFactoryDescriptor<TService>(options, lifetime);
        collection.TryAdd(descriptor);

        return collection;
    }

    /// <summary>
    /// Adds the Amazon service client to the dependency injection framework if the service type hasn't already been registered.
    /// The Amazon service client is not created until it is requested. If the ServiceLifetime property is set to Singleton,
    /// the default, then the same instance will be reused for the lifetime of the process and the object should not be disposed.
    /// </summary>
    /// <typeparam name="TService">The AWS service interface, like IAmazonS3.</typeparam>
    /// <param name="collection"></param>
    /// <param name="lifetime">The lifetime of the service client created. The default is Singleton.</param>
    /// <returns>Returns back the IServiceCollection to continue the fluent system of IServiceCollection.</returns>
    public static IServiceCollection TryAddAWSServiceLocalStack<TService>(this IServiceCollection collection, ServiceLifetime lifetime = ServiceLifetime.Singleton) where TService : IAmazonService
    {
        return TryAddAWSServiceLocalStack<TService>(collection, null, lifetime);
    }

    /// <summary>
    /// Adds the Amazon service client to the dependency injection framework if the service type hasn't already been registered.
    /// The Amazon service client is not created until it is requested. If the ServiceLifetime property is set to Singleton,
    /// the default, then the same instance will be reused for the lifetime of the process and the object should not be disposed.
    /// </summary>
    /// <typeparam name="TService">The AWS service interface, like IAmazonS3.</typeparam>
    /// <param name="collection"></param>
    /// <param name="options">The AWS options used to create the service client overriding the default AWS options added using AddDefaultAWSOptions.</param>
    /// <param name="lifetime">The lifetime of the service client created. The default is Singleton.</param>
    /// <returns>Returns back the IServiceCollection to continue the fluent system of IServiceCollection.</returns>
    public static IServiceCollection TryAddAWSServiceLocalStack<TService>(this IServiceCollection collection, AWSOptions? options,
                                                                          ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService
    {
        return TryAddAwsService<TService>(collection, options, lifetime);
    }

    private static IServiceCollection AddLocalStackServices(this IServiceCollection services)
    {
        services.AddTransient<IConfig, Config>(provider =>
                {
                    ConfigOptions options = provider.GetRequiredService<IOptions<ConfigOptions>>().Value;

                    return new Config(options);
                })
                .AddSingleton<ISessionReflection, SessionReflection>()
                .AddSingleton<ISession, Session>(provider =>
                {
                    SessionOptions sessionOptions = provider.GetRequiredService<IOptions<SessionOptions>>().Value;
                    var config = provider.GetRequiredService<IConfig>();
                    var sessionReflection = provider.GetRequiredService<ISessionReflection>();

                    return new Session(sessionOptions, config, sessionReflection);
                })
                .AddSingleton<IAwsClientFactoryWrapper, AwsClientFactoryWrapper>();

        return services;
    }

    private static ServiceDescriptor GetServiceFactoryDescriptor<TService>(AWSOptions? options, ServiceLifetime lifetime,
        Action<ClientConfig, IServiceProvider>? configAction = null)
        where TService : IAmazonService
        => new(typeof(TService), provider => CreateClient<TService>(provider, options, configAction), lifetime);

    private static AmazonServiceClient CreateClient<TService>(IServiceProvider provider, AWSOptions? options,
        Action<ClientConfig, IServiceProvider>? configAction) where TService : IAmazonService
    {
        if (!provider.GetRequiredService<IOptions<LocalStackOptions>>().Value.UseLocalStack)
        {
            return configAction is null
                ? provider.GetRequiredService<IAwsClientFactoryWrapper>().CreateServiceClient<TService>(provider, options)
                : AwsClientFactoryWrapper.Create<TService>(provider, options, configAction);
        }

        var session = provider.GetRequiredService<ISession>();

        if (configAction is null)
        {
            return session.CreateClientByInterface<TService>();
        }

        if (session is not IConfigurableSession configurable)
        {
            throw new LocalStackClientConfigurationException(
                $"A configAction requires an ISession that implements IConfigurableSession; {session.GetType()} does not.");
        }

        return configurable.CreateClientByInterface<TService>(config => configAction(config, provider));
    }
}
