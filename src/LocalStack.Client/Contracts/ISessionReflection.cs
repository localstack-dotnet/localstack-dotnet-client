namespace LocalStack.Client.Contracts;

public interface ISessionReflection
{
    public IServiceMetadata ExtractServiceMetadata<TClient>() where TClient : AmazonServiceClient;

    public IServiceMetadata ExtractServiceMetadata(Type clientType);

    public ClientConfig CreateClientConfig<TClient>() where TClient : AmazonServiceClient;

    public ClientConfig CreateClientConfig(Type clientType);

    public bool SetForcePathStyle(ClientConfig clientConfig, bool value = true);

    /// <summary>Changes the region of a client after it was created.</summary>
    /// <remarks>
    /// A client with a <c>ServiceURL</c> keeps it and signs for the new region through <c>AuthenticationRegion</c>; its
    /// <c>RegionEndpoint</c> is left as it was. Any other client gets the new <c>RegionEndpoint</c>, which a proxy-mode client
    /// reaches through its proxy. Assigning <c>Config.RegionEndpoint</c> directly instead clears a <c>ServiceURL</c>.
    /// </remarks>
    public void SetClientRegion(AmazonServiceClient amazonServiceClient, string systemName);
}
