namespace LocalStack.Client.Clients;

/// <summary>Creates a client of the implementation type that the caller names.</summary>
internal sealed class ImplementationClientFactory(Type implType, ISessionReflection sessionReflection) : ReflectedClientFactory(implType, sessionReflection)
{
    public override AmazonServiceClient CreateClient(AWSCredentials credentials, ClientConfig clientConfig)
    {
#if NET10_0_OR_GREATER
        if (TryCreateGenerated(credentials, clientConfig, out AmazonServiceClient? client))
        {
            return client ?? throw new MissingMethodException($"Constructor on type '{ClientType.FullName}' not found.");
        }

        if (!ReflectionFallback.IsSupported)
        {
            throw new NotSupportedException($"Client type {ClientType} was not present when the application was compiled.");
        }
#endif

        return CreateByReflection(ClientType, credentials, clientConfig);
    }

#if NET10_0_OR_GREATER
    [RequiresUnreferencedCode("Dynamically loaded client constructors require their original reflection metadata.")]
#endif
    private static AmazonServiceClient CreateByReflection(Type clientType, AWSCredentials credentials, ClientConfig clientConfig) =>
        (AmazonServiceClient)Activator.CreateInstance(clientType, credentials, clientConfig)!;
}
