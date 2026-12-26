using System.Runtime.CompilerServices;

namespace LocalStack.Client.Extensions;

public static partial class ServiceCollectionExtensions
{
    /// <summary>Adds a factory for the default AWS options that AWS service clients are created with.</summary>
    /// <param name="collection">The collection to add to.</param>
    /// <param name="implementationFactory">Creates the default AWS options.</param>
    /// <param name="lifetime">The lifetime of the options. The default is Singleton.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddDefaultAwsOptions(this IServiceCollection collection,
        Func<IServiceProvider, AWSOptions> implementationFactory, ServiceLifetime lifetime = ServiceLifetime.Singleton) =>
        collection.AddDefaultAWSOptions(implementationFactory, lifetime);

    /// <summary>Adds the default AWS options if none are registered yet.</summary>
    /// <param name="collection">The collection to add to.</param>
    /// <param name="options">The default AWS options that AWS service clients are created with.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection TryAddDefaultAwsOptions(this IServiceCollection collection, AWSOptions options) =>
        collection.TryAddDefaultAWSOptions(options);

    /// <summary>Adds a factory for the default AWS options if none are registered yet.</summary>
    /// <param name="collection">The collection to add to.</param>
    /// <param name="implementationFactory">Creates the default AWS options.</param>
    /// <param name="lifetime">The lifetime of the options. The default is Singleton.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection TryAddDefaultAwsOptions(this IServiceCollection collection,
        Func<IServiceProvider, AWSOptions> implementationFactory, ServiceLifetime lifetime = ServiceLifetime.Singleton) =>
        collection.TryAddDefaultAWSOptions(implementationFactory, lifetime);

    /// <inheritdoc cref="AddAwsService{TService}(IServiceCollection, AWSOptions, Action{ClientConfig, IServiceProvider}, ServiceLifetime)"/>
    // Prefer the existing options overloads for untyped nulls on compilers that understand priority.
    [OverloadResolutionPriority(-1)]
    public static IServiceCollection AddAwsService<TService>(this IServiceCollection collection,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService => collection.AddAwsService<TService>(null, configAction, lifetime);

    /// <summary>Adds a client for the AWS service. The client is created when it is first requested.</summary>
    /// <typeparam name="TService">The AWS service interface, like IAmazonS3.</typeparam>
    /// <param name="collection">The collection to add to.</param>
    /// <param name="options">The AWS options for this client instead of the default ones. LocalStack mode ignores them.</param>
    /// <param name="configAction">Changes the configuration of each new client. It must not change the endpoint or the signing region in LocalStack mode.</param>
    /// <param name="lifetime">The lifetime of the service client. The default is Singleton.</param>
    /// <returns>The same collection.</returns>
    [OverloadResolutionPriority(-1)]
    public static IServiceCollection AddAwsService<TService>(this IServiceCollection collection, AWSOptions? options,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService =>
        Register(collection, GetServiceFactoryDescriptor<TService>(options, lifetime, configAction), tryAdd: false);

    /// <inheritdoc cref="TryAddAwsService{TService}(IServiceCollection, AWSOptions, Action{ClientConfig, IServiceProvider}, ServiceLifetime)"/>
    [OverloadResolutionPriority(-1)]
    public static IServiceCollection TryAddAwsService<TService>(this IServiceCollection collection,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService => collection.TryAddAwsService<TService>(null, configAction, lifetime);

    /// <summary>Adds a client for the AWS service if the service type is not registered yet. The client is created when it is first requested.</summary>
    /// <typeparam name="TService">The AWS service interface, like IAmazonS3.</typeparam>
    /// <param name="collection">The collection to add to.</param>
    /// <param name="options">The AWS options for this client instead of the default ones. LocalStack mode ignores them.</param>
    /// <param name="configAction">Changes the configuration of each new client. It must not change the endpoint or the signing region in LocalStack mode.</param>
    /// <param name="lifetime">The lifetime of the service client. The default is Singleton.</param>
    /// <returns>The same collection.</returns>
    [OverloadResolutionPriority(-1)]
    public static IServiceCollection TryAddAwsService<TService>(this IServiceCollection collection, AWSOptions? options,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService =>
        Register(collection, GetServiceFactoryDescriptor<TService>(options, lifetime, configAction), tryAdd: true);

#if NET10_0_OR_GREATER
    /// <inheritdoc cref="AddKeyedAwsService{TService}(IServiceCollection, object, AWSOptions, Action{ClientConfig, IServiceProvider}, ServiceLifetime)"/>
    public static IServiceCollection AddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        ServiceLifetime lifetime = ServiceLifetime.Singleton) where TService : IAmazonService =>
        collection.AddKeyedAwsService<TService>(serviceKey, null, null, lifetime);

    /// <inheritdoc cref="AddKeyedAwsService{TService}(IServiceCollection, object, AWSOptions, Action{ClientConfig, IServiceProvider}, ServiceLifetime)"/>
    public static IServiceCollection AddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        AWSOptions? options, ServiceLifetime lifetime = ServiceLifetime.Singleton) where TService : IAmazonService =>
        collection.AddKeyedAwsService<TService>(serviceKey, options, null, lifetime);

    /// <inheritdoc cref="AddKeyedAwsService{TService}(IServiceCollection, object, AWSOptions, Action{ClientConfig, IServiceProvider}, ServiceLifetime)"/>
    [OverloadResolutionPriority(-1)]
    public static IServiceCollection AddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService => collection.AddKeyedAwsService<TService>(serviceKey, null, configAction, lifetime);

    /// <summary>Adds a client for the AWS service under a key. The client is created when it is first requested.</summary>
    /// <typeparam name="TService">The AWS service interface, like IAmazonS3.</typeparam>
    /// <param name="collection">The collection to add to.</param>
    /// <param name="serviceKey">The key of the registration. Null registers the client without a key.</param>
    /// <param name="options">The AWS options for this client instead of the default ones. LocalStack mode ignores them.</param>
    /// <param name="configAction">Changes the configuration of each new client. It must not change the endpoint or the signing region in LocalStack mode.</param>
    /// <param name="lifetime">The lifetime of the service client. The default is Singleton.</param>
    /// <returns>The same collection.</returns>
    [OverloadResolutionPriority(-1)]
    public static IServiceCollection AddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        AWSOptions? options, Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService =>
        Register(collection, KeyedDescriptor<TService>(serviceKey, options, configAction, lifetime), tryAdd: false);

    /// <inheritdoc cref="TryAddKeyedAwsService{TService}(IServiceCollection, object, AWSOptions, Action{ClientConfig, IServiceProvider}, ServiceLifetime)"/>
    public static IServiceCollection TryAddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        ServiceLifetime lifetime = ServiceLifetime.Singleton) where TService : IAmazonService =>
        collection.TryAddKeyedAwsService<TService>(serviceKey, null, null, lifetime);

    /// <inheritdoc cref="TryAddKeyedAwsService{TService}(IServiceCollection, object, AWSOptions, Action{ClientConfig, IServiceProvider}, ServiceLifetime)"/>
    public static IServiceCollection TryAddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        AWSOptions? options, ServiceLifetime lifetime = ServiceLifetime.Singleton) where TService : IAmazonService =>
        collection.TryAddKeyedAwsService<TService>(serviceKey, options, null, lifetime);

    /// <inheritdoc cref="TryAddKeyedAwsService{TService}(IServiceCollection, object, AWSOptions, Action{ClientConfig, IServiceProvider}, ServiceLifetime)"/>
    [OverloadResolutionPriority(-1)]
    public static IServiceCollection TryAddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService => collection.TryAddKeyedAwsService<TService>(serviceKey, null, configAction, lifetime);

    /// <summary>Adds a client for the AWS service under a key if the service type is not registered with that key yet. The client is created when it is first requested.</summary>
    /// <typeparam name="TService">The AWS service interface, like IAmazonS3.</typeparam>
    /// <param name="collection">The collection to add to.</param>
    /// <param name="serviceKey">The key of the registration. Null registers the client without a key.</param>
    /// <param name="options">The AWS options for this client instead of the default ones. LocalStack mode ignores them.</param>
    /// <param name="configAction">Changes the configuration of each new client. It must not change the endpoint or the signing region in LocalStack mode.</param>
    /// <param name="lifetime">The lifetime of the service client. The default is Singleton.</param>
    /// <returns>The same collection.</returns>
    [OverloadResolutionPriority(-1)]
    public static IServiceCollection TryAddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        AWSOptions? options, Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService =>
        Register(collection, KeyedDescriptor<TService>(serviceKey, options, configAction, lifetime), tryAdd: true);

    private static ServiceDescriptor KeyedDescriptor<TService>(object? key, AWSOptions? options,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime) where TService : IAmazonService =>
        new(typeof(TService), key, (provider, _) => CreateClient<TService>(provider, options, configAction), lifetime);
#endif

    private static IServiceCollection Register(IServiceCollection collection, ServiceDescriptor descriptor, bool tryAdd)
    {
        if (collection is null)
        {
            throw new ArgumentNullException(nameof(collection));
        }

        if (tryAdd)
        {
            collection.TryAdd(descriptor);
        }
        else
        {
            collection.Add(descriptor);
        }

        return collection;
    }
}
