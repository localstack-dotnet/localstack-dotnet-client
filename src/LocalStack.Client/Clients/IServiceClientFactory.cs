namespace LocalStack.Client.Clients;

/// <summary>Configures and constructs the client of one AWS service. The session decides where that client sends its requests.</summary>
internal interface IServiceClientFactory
{
    string ServiceId { get; }

    ClientConfig CreateConfig();

    /// <summary>Creates another configuration of the same type without the injected helper, or returns null when none can be created.</summary>
    ClientConfig? CreateFreshConfig(ClientConfig clientConfig);

    void ForcePathStyle(ClientConfig clientConfig);

    AmazonServiceClient CreateClient(AWSCredentials credentials, ClientConfig clientConfig);
}
