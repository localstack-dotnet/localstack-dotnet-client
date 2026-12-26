namespace LocalStack.Client.Contracts;

/// <summary>Creates and changes AWS SDK types that a session knows only at run time.</summary>
/// <remarks>
/// A session decides the endpoint, the proxy and the signing region on the configuration that <see cref="CreateClientConfig(Type)" />
/// returns, so an implementation returns a new one, sets none of the three on it, and does not read its <c>ServiceURL</c>.
/// </remarks>
public interface ISessionReflection
{
    /// <summary>Returns the metadata of a service client, with the service ID that <see cref="IConfig" /> looks up.</summary>
    public IServiceMetadata ExtractServiceMetadata<TClient>() where TClient : AmazonServiceClient;

    /// <summary>Returns the metadata of a service client, with the service ID that <see cref="IConfig" /> looks up.</summary>
    /// <param name="clientType">The type of the service client, such as <c>AmazonS3Client</c>.</param>
    public IServiceMetadata ExtractServiceMetadata(Type clientType);

    /// <summary>Creates a new configuration of the type that a service client takes.</summary>
    public ClientConfig CreateClientConfig<TClient>() where TClient : AmazonServiceClient;

    /// <summary>Creates a new configuration of the type that a service client takes.</summary>
    /// <param name="clientType">The type of the service client, such as <c>AmazonS3Client</c>.</param>
    public ClientConfig CreateClientConfig(Type clientType);

    /// <summary>Sets <c>ForcePathStyle</c>, which puts an S3 bucket into the path of the URL and not into the host name.</summary>
    /// <param name="clientConfig">The configuration to change.</param>
    /// <param name="value">The new value.</param>
    /// <returns>False when the configuration has no such property.</returns>
    public bool SetForcePathStyle(ClientConfig clientConfig, bool value = true);

    /// <summary>Changes the region of a client after it was created.</summary>
    /// <remarks>
    /// A client with a <c>ServiceURL</c> keeps it and signs for the new region through <c>AuthenticationRegion</c>; its
    /// <c>RegionEndpoint</c> is left as it was. Any other client gets the new <c>RegionEndpoint</c>, which a proxy-mode client
    /// reaches through its proxy. Assigning <c>Config.RegionEndpoint</c> directly instead clears a <c>ServiceURL</c>.
    /// </remarks>
    public void SetClientRegion(AmazonServiceClient amazonServiceClient, string systemName);
}
