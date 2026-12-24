namespace LocalStack.Client.Utils;

public class SessionReflection : ISessionReflection
{
    public IServiceMetadata ExtractServiceMetadata<TClient>() where TClient : AmazonServiceClient
    {
        Type clientType = typeof(TClient);

        return ExtractServiceMetadata(clientType);
    }

    public IServiceMetadata ExtractServiceMetadata(Type clientType)
    {
        if (clientType == null)
        {
            throw new ArgumentNullException(nameof(clientType));
        }

#if NET10_0_OR_GREATER
        if (GeneratedClientRegistry.TryGetClient(clientType, out GeneratedClientRegistry.ClientEntry? entry))
        {
            return entry.Metadata();
        }

        if (ReflectionFallback.IsSupported)
        {
            return ExtractLegacyServiceMetadata(clientType);
        }
        else
        {
            throw new InvalidOperationException($"Invalid service type {clientType}");
        }
#else
        return ExtractLegacyServiceMetadata(clientType);
#endif
    }

#if NET10_0_OR_GREATER
    [RequiresUnreferencedCode("Dynamically loaded client metadata requires its original private fields.")]
#endif
    private static IServiceMetadata ExtractLegacyServiceMetadata(Type clientType)
    {
#pragma warning disable S3011 // The legacy fallback requires the SDK client's private serviceMetadata field.
        FieldInfo serviceMetadataField = clientType.GetField("serviceMetadata", BindingFlags.Static | BindingFlags.NonPublic) ??
                                         throw new InvalidOperationException($"Invalid service type {clientType}");
#pragma warning restore S3011

        return (IServiceMetadata)(serviceMetadataField.GetValue(null) ??
                                  throw new InvalidOperationException($"Service metadata is null for service type {clientType}"));
    }

    public ClientConfig CreateClientConfig<TClient>() where TClient : AmazonServiceClient
    {
        Type clientType = typeof(TClient);

        return CreateClientConfig(clientType);
    }

    public ClientConfig CreateClientConfig(Type clientType)
    {
        if (clientType == null)
        {
            throw new ArgumentNullException(nameof(clientType));
        }

#if NET10_0_OR_GREATER
        if (GeneratedClientRegistry.TryGetClient(clientType, out GeneratedClientRegistry.ClientEntry? entry))
        {
            return entry.CreateConfig();
        }

        if (ReflectionFallback.IsSupported)
        {
            return CreateLegacyClientConfig(clientType);
        }
        else
        {
            throw new InvalidOperationException("Sequence contains no matching element");
        }
#else
        return CreateLegacyClientConfig(clientType);
#endif
    }

#if NET10_0_OR_GREATER
    [RequiresUnreferencedCode("Dynamically loaded configurations require their original constructors.")]
#endif
    private static ClientConfig CreateLegacyClientConfig(Type clientType)
    {
        ConstructorInfo clientConstructorInfo = FindConstructorWithCredentialsAndClientConfig(clientType);
        ParameterInfo clientConfigParam = clientConstructorInfo.GetParameters()[1];

        return (ClientConfig)(Activator.CreateInstance(clientConfigParam.ParameterType) ??
                              throw new InvalidOperationException($"Cannot create client configuration type {clientConfigParam.ParameterType}"));
    }

    public void SetClientRegion(AmazonServiceClient amazonServiceClient, string systemName)
    {
        if (amazonServiceClient == null)
        {
            throw new ArgumentNullException(nameof(amazonServiceClient));
        }

        // An explicit endpoint stays (ADR 0005): the RegionEndpoint setter would clear ServiceURL, and the client would leave it.
        if (amazonServiceClient.Config is ClientConfig { ServiceURL: { Length: > 0 } } explicitConfig)
        {
#if NET10_0_OR_GREATER
            explicitConfig.AuthenticationRegion = SigningRegion(explicitConfig, systemName, WrapsRegionErrors(explicitConfig),
                () => Session.CreateFreshConfig(amazonServiceClient.GetType(), explicitConfig));
#else
            // The reflection path, the only one here, lets the SDK's exception through unwrapped, as 3.0.0 did.
            explicitConfig.AuthenticationRegion = SigningRegion(explicitConfig, systemName, wrapErrors: false,
                () => Session.CreateLegacyConfig(explicitConfig.GetType()));
#endif
            return;
        }

#if NET10_0_OR_GREATER
        if (amazonServiceClient.Config is ClientConfig clientConfig &&
            GeneratedClientRegistry.TryGetConfig(clientConfig.GetType(), out GeneratedClientRegistry.ConfigEntry? entry) && entry.PlainRegion)
        {
            SetPlainClientRegion(clientConfig, systemName);
            return;
        }

        if (ReflectionFallback.IsSupported)
        {
            SetLegacyClientRegion(amazonServiceClient, systemName);
        }
        else if (amazonServiceClient.Config is ClientConfig plainConfig)
        {
            SetPlainClientRegion(plainConfig, systemName);
        }
#else
        SetLegacyClientRegion(amazonServiceClient, systemName);
#endif
    }

#if NET10_0_OR_GREATER
    // Whether the path a RegionEndpoint assignment takes for this configuration wraps the SDK's AmazonClientException in a
    // TargetInvocationException, as 3.0.0 did: the generated plain-region path and the plain path wrap; the reflection fallback
    // lets it through unwrapped, as the net472 and netstandard2.0 assets do. The explicit-endpoint branch throws the same
    // shape for the same configuration type and fallback setting.
    private static bool WrapsRegionErrors(ClientConfig config) =>
        (GeneratedClientRegistry.TryGetConfig(config.GetType(), out GeneratedClientRegistry.ConfigEntry? entry) && entry.PlainRegion) || !ReflectionFallback.IsSupported;

#endif

    private static string SigningRegion(ClientConfig liveConfig, string systemName, bool wrapErrors, Func<ClientConfig?> createFresh)
    {
        RegionEndpoint region = GetSigningRegionEndpoint(systemName, wrapErrors);
        ClientConfig? probe = RegionEndpointRejection.TryCreateFresh(liveConfig, createFresh);
        if (probe is not null)
        {
            try
            {
                // Match endpoint creation through the SDK setter. The explicit endpoint keeps FIPS off on the live config.
                probe.RegionEndpoint = region;
                return probe.RegionEndpoint.SystemName;
            }
            catch (AmazonClientException exception) when (wrapErrors)
            {
                throw new TargetInvocationException(exception);
            }
        }

        // Some custom configurations require constructor arguments. Keep the existing normalization when there is no probe.
        // This fallback leaves embedded markers such as bedrock-fips-ca-central-1 intact. The SDK normalizes those markers.
        const string fipsPrefix = "fips-";
        const string fipsSuffix = "-fips";

        string name = region.SystemName;
        if (name.StartsWith(fipsPrefix, StringComparison.Ordinal))
        {
            name = name.Substring(fipsPrefix.Length);
        }

        if (name.EndsWith(fipsSuffix, StringComparison.Ordinal))
        {
            name = name.Substring(0, name.Length - fipsSuffix.Length);
        }

        return GetSigningRegionEndpoint(name, wrapErrors).SystemName;
    }

    private static RegionEndpoint GetSigningRegionEndpoint(string systemName, bool wrapErrors)
    {
        try
        {
            return RegionEndpoint.GetBySystemName(systemName);
        }
        catch (AmazonClientException exception) when (wrapErrors)
        {
            throw new TargetInvocationException(exception);
        }
    }

#if NET10_0_OR_GREATER
    private static void SetPlainClientRegion(ClientConfig config, string systemName)
    {
        try
        {
            config.RegionEndpoint = RegionEndpoint.GetBySystemName(systemName);
        }
        catch (Exception e)
        {
            throw new TargetInvocationException(e);
        }
    }

    [RequiresUnreferencedCode("Dynamically loaded configurations require their original properties.")]
#endif
    private static void SetLegacyClientRegion(AmazonServiceClient amazonServiceClient, string systemName)
    {
        PropertyInfo? regionEndpointProperty = amazonServiceClient.Config.GetType()
                                                                  .GetProperty(nameof(amazonServiceClient.Config.RegionEndpoint),
                                                                               BindingFlags.Public | BindingFlags.Instance);
        regionEndpointProperty?.SetValue(amazonServiceClient.Config, RegionEndpoint.GetBySystemName(systemName));
    }

    public bool SetForcePathStyle(ClientConfig clientConfig, bool value = true)
    {
        if (clientConfig == null)
        {
            throw new ArgumentNullException(nameof(clientConfig));
        }

#if NET10_0_OR_GREATER
        if (S3ForcePathStyle.TrySet(clientConfig, value))
        {
            return true;
        }
#endif
#if NET10_0_OR_GREATER
        if (GeneratedClientRegistry.TryGetConfig(clientConfig.GetType(), out GeneratedClientRegistry.ConfigEntry? entry) && entry.Style != null)
        {
            return entry.Style(clientConfig, value);
        }

        if (ReflectionFallback.IsSupported)
        {
            return SetLegacyForcePathStyle(clientConfig, value);
        }

        return false;
#else
        return SetLegacyForcePathStyle(clientConfig, value);
#endif
    }

#if NET10_0_OR_GREATER
    [RequiresUnreferencedCode("Dynamically loaded configurations require their original properties.")]
#endif
    private static bool SetLegacyForcePathStyle(ClientConfig clientConfig, bool value)
    {
        PropertyInfo? forcePathStyleProperty = clientConfig.GetType().GetProperty("ForcePathStyle", BindingFlags.Public | BindingFlags.Instance);

        if (forcePathStyleProperty == null)
        {
            return false;
        }

        forcePathStyleProperty.SetValue(clientConfig, value);

        return true;
    }

#if NET10_0_OR_GREATER
    [RequiresUnreferencedCode("Dynamically loaded clients require their original constructors.")]
#endif
    private static ConstructorInfo FindConstructorWithCredentialsAndClientConfig(Type clientType)
    {
        return clientType.GetConstructors(BindingFlags.Instance | BindingFlags.Public)
                         .Single(info =>
                         {
                             ParameterInfo[] parameterInfos = info.GetParameters();

                             if (parameterInfos.Length != 2)
                             {
                                 return false;
                             }

                             ParameterInfo credentialsParameter = parameterInfos[0];
                             ParameterInfo clientConfigParameter = parameterInfos[1];

                             return string.Equals(credentialsParameter.Name, "credentials", StringComparison.Ordinal) &&
                                    credentialsParameter.ParameterType == typeof(AWSCredentials) &&
                                    string.Equals(clientConfigParameter.Name, "clientConfig", StringComparison.Ordinal) &&
                                    clientConfigParameter.ParameterType.IsSubclassOf(typeof(ClientConfig));
                         });
    }
}
