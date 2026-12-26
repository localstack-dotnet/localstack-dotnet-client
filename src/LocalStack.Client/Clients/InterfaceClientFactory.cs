namespace LocalStack.Client.Clients;

/// <summary>Creates the client that implements a service interface. The SDK names them alike: IAmazonS3 and AmazonS3Client.</summary>
internal sealed class InterfaceClientFactory(Type serviceInterfaceType, ISessionReflection sessionReflection)
    : ReflectedClientFactory(FindClientType(serviceInterfaceType), sessionReflection)
{
    public override AmazonServiceClient CreateClient(AWSCredentials credentials, ClientConfig clientConfig)
    {
        AmazonServiceClient? client = null;

#if NET10_0_OR_GREATER
        if (!TryCreateGenerated(credentials, clientConfig, out client) && ReflectionFallback.IsSupported)
        {
            client = CreateByReflection(ClientType, credentials, clientConfig);
        }
#else
        client = CreateByReflection(ClientType, credentials, clientConfig);
#endif

        return client ?? throw new AmazonClientException(
            $"Service client {ClientType.FullName} missing a constructor with parameters AWSCredentials and {clientConfig.GetType().FullName}.");
    }

    private static Type FindClientType(Type serviceInterfaceType)
    {
        if (serviceInterfaceType is null)
        {
            throw new ArgumentNullException(nameof(serviceInterfaceType));
        }

        var name = $"{serviceInterfaceType.Namespace}.{serviceInterfaceType.Name.Substring(1)}Client";
        Type? clientType = null;
#if NET10_0_OR_GREATER
        clientType = GeneratedClientRegistry.FindClient(serviceInterfaceType.Assembly, name);

        if (clientType is null && ReflectionFallback.IsSupported)
        {
            clientType = FindByReflection(serviceInterfaceType.Assembly, name);
        }
#else
        clientType = FindByReflection(serviceInterfaceType.Assembly, name);
#endif

        return clientType ?? throw new AmazonClientException($"Failed to find service client {name} which implements {serviceInterfaceType.FullName}.");
    }

#if NET10_0_OR_GREATER
    [RequiresUnreferencedCode("Dynamically loaded client types require their original reflection metadata.")]
#endif
    private static Type? FindByReflection(Assembly assembly, string name) => assembly.GetType(name);

#if NET10_0_OR_GREATER
    [RequiresUnreferencedCode("Dynamically loaded client constructors require their original reflection metadata.")]
#endif
    private static AmazonServiceClient? CreateByReflection(Type clientType, AWSCredentials credentials, ClientConfig clientConfig)
    {
        ConstructorInfo? constructor = clientType.GetConstructor(new[] { typeof(AWSCredentials), clientConfig.GetType() });

        return (AmazonServiceClient?)constructor?.Invoke(new object[] { credentials, clientConfig });
    }
}
