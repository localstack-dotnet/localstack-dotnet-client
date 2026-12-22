using System.Runtime.CompilerServices;

namespace LocalStack.Client.Extensions;

public static partial class ServiceCollectionExtensions
{
    public static IServiceCollection AddDefaultAwsOptions(this IServiceCollection collection,
        Func<IServiceProvider, AWSOptions> implementationFactory, ServiceLifetime lifetime = ServiceLifetime.Singleton) =>
        collection.AddDefaultAWSOptions(implementationFactory, lifetime);

    public static IServiceCollection TryAddDefaultAwsOptions(this IServiceCollection collection, AWSOptions options) =>
        collection.TryAddDefaultAWSOptions(options);

    public static IServiceCollection TryAddDefaultAwsOptions(this IServiceCollection collection,
        Func<IServiceProvider, AWSOptions> implementationFactory, ServiceLifetime lifetime = ServiceLifetime.Singleton) =>
        collection.TryAddDefaultAWSOptions(implementationFactory, lifetime);

    /// <summary>Prefer the existing options overloads for untyped nulls on compilers that understand priority.</summary>
    [OverloadResolutionPriority(-1)]
    public static IServiceCollection AddAwsService<TService>(this IServiceCollection collection,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService => collection.AddAwsService<TService>(null, configAction, lifetime);

    [OverloadResolutionPriority(-1)]
    public static IServiceCollection AddAwsService<TService>(this IServiceCollection collection, AWSOptions? options,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService =>
        Register(collection, GetServiceFactoryDescriptor<TService>(options, lifetime, configAction), tryAdd: false);

    [OverloadResolutionPriority(-1)]
    public static IServiceCollection TryAddAwsService<TService>(this IServiceCollection collection,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService => collection.TryAddAwsService<TService>(null, configAction, lifetime);

    [OverloadResolutionPriority(-1)]
    public static IServiceCollection TryAddAwsService<TService>(this IServiceCollection collection, AWSOptions? options,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService =>
        Register(collection, GetServiceFactoryDescriptor<TService>(options, lifetime, configAction), tryAdd: true);

#if NET10_0_OR_GREATER
    public static IServiceCollection AddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        ServiceLifetime lifetime = ServiceLifetime.Singleton) where TService : IAmazonService =>
        collection.AddKeyedAwsService<TService>(serviceKey, null, null, lifetime);

    public static IServiceCollection AddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        AWSOptions? options, ServiceLifetime lifetime = ServiceLifetime.Singleton) where TService : IAmazonService =>
        collection.AddKeyedAwsService<TService>(serviceKey, options, null, lifetime);

    [OverloadResolutionPriority(-1)]
    public static IServiceCollection AddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService => collection.AddKeyedAwsService<TService>(serviceKey, null, configAction, lifetime);

    [OverloadResolutionPriority(-1)]
    public static IServiceCollection AddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        AWSOptions? options, Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService =>
        Register(collection, KeyedDescriptor<TService>(serviceKey, options, configAction, lifetime), tryAdd: false);

    public static IServiceCollection TryAddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        ServiceLifetime lifetime = ServiceLifetime.Singleton) where TService : IAmazonService =>
        collection.TryAddKeyedAwsService<TService>(serviceKey, null, null, lifetime);

    public static IServiceCollection TryAddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        AWSOptions? options, ServiceLifetime lifetime = ServiceLifetime.Singleton) where TService : IAmazonService =>
        collection.TryAddKeyedAwsService<TService>(serviceKey, options, null, lifetime);

    [OverloadResolutionPriority(-1)]
    public static IServiceCollection TryAddKeyedAwsService<TService>(this IServiceCollection collection, object? serviceKey,
        Action<ClientConfig, IServiceProvider>? configAction, ServiceLifetime lifetime = ServiceLifetime.Singleton)
        where TService : IAmazonService => collection.TryAddKeyedAwsService<TService>(serviceKey, null, configAction, lifetime);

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
