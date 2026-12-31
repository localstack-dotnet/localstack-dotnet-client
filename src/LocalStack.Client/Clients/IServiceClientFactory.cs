namespace LocalStack.Client.Clients;

/// <summary>Configures and constructs the client of one AWS service. The session decides where that client sends its requests.</summary>
internal interface IServiceClientFactory
{
    public string ServiceId { get; }

    public ClientConfig CreateConfig();

    /// <summary>Creates a new configuration of the type without the injected helper, or returns null when none can be created.</summary>
    public ClientConfig? CreateFreshConfig(Type configType);

    public void ForcePathStyle(ClientConfig clientConfig);

    public AmazonServiceClient CreateClient(AWSCredentials credentials, ClientConfig clientConfig);
}
