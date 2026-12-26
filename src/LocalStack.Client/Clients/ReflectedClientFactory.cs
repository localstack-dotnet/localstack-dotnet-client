namespace LocalStack.Client.Clients;

/// <summary>Works on a client type that is known only at run time: through the generated registry, or through reflection where that is allowed.</summary>
internal abstract class ReflectedClientFactory(Type clientType, ISessionReflection sessionReflection) : IServiceClientFactory
{
    protected Type ClientType { get; } = clientType;

    public string ServiceId => sessionReflection.ExtractServiceMetadata(ClientType).ServiceId;

    public ClientConfig CreateConfig() => sessionReflection.CreateClientConfig(ClientType);

    public void ForcePathStyle(ClientConfig clientConfig) => sessionReflection.SetForcePathStyle(clientConfig);

    public abstract AmazonServiceClient CreateClient(AWSCredentials credentials, ClientConfig clientConfig);

    public ClientConfig? CreateFreshConfig(ClientConfig clientConfig)
    {
        Type configType = clientConfig.GetType();
#if NET10_0_OR_GREATER
        if (GeneratedClientRegistry.TryGetClient(ClientType, out GeneratedClientRegistry.ClientEntry? entry))
        {
            ClientConfig generated = entry.CreateConfig();

            if (generated.GetType() == configType)
            {
                return generated;
            }
        }

        if (!ReflectionFallback.IsSupported)
        {
            return null;
        }
#endif

        return CreateConfigByReflection(configType);
    }

#if NET10_0_OR_GREATER
    /// <summary>Whether the generated registry knows the client type, and the client it creates.</summary>
    protected bool TryCreateGenerated(AWSCredentials credentials, ClientConfig clientConfig, out AmazonServiceClient? client)
    {
        client = null;

        if (!GeneratedClientRegistry.TryGetClient(ClientType, out GeneratedClientRegistry.ClientEntry? entry))
        {
            return false;
        }

        try
        {
            client = entry.Create(credentials, clientConfig);
        }
        catch (Exception exception)
        {
            throw new TargetInvocationException(exception);
        }

        return true;
    }
#endif

#if NET10_0_OR_GREATER
    [RequiresUnreferencedCode("Dynamically loaded configurations require their original constructors.")]
#endif
    private static ClientConfig? CreateConfigByReflection(Type configType) => Activator.CreateInstance(configType) as ClientConfig;
}
