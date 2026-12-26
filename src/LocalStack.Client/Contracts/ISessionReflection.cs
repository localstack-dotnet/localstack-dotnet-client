namespace LocalStack.Client.Contracts;

/// <summary>Creates and changes AWS SDK types that a session knows only at run time.</summary>
/// <remarks>
/// A session decides the endpoint, the proxy and the signing region on the configuration that <see cref="CreateClientConfig(Type)" />
/// returns, so an implementation returns a new one, sets none of the three on it, and does not read its <c>ServiceURL</c>.
/// </remarks>
public interface ISessionReflection
{
    IServiceMetadata ExtractServiceMetadata<TClient>() where TClient : AmazonServiceClient;

    IServiceMetadata ExtractServiceMetadata(Type clientType);

    ClientConfig CreateClientConfig<TClient>() where TClient : AmazonServiceClient;

    ClientConfig CreateClientConfig(Type clientType);

    bool SetForcePathStyle(ClientConfig clientConfig, bool value = true);

    /// <summary>Changes the region of a client after it was created.</summary>
    /// <remarks>
    /// A client with a <c>ServiceURL</c> keeps it and signs for the new region through <c>AuthenticationRegion</c>; its
    /// <c>RegionEndpoint</c> is left as it was. Any other client gets the new <c>RegionEndpoint</c>, which a proxy-mode client
    /// reaches through its proxy. Assigning <c>Config.RegionEndpoint</c> directly instead clears a <c>ServiceURL</c>.
    /// </remarks>
    void SetClientRegion(AmazonServiceClient amazonServiceClient, string systemName);
}