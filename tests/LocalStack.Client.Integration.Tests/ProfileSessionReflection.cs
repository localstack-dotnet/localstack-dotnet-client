using Amazon.Runtime.Internal;

namespace LocalStack.Client.Integration.Tests;

/// <summary>Adds a profile to the default helper's configuration, as an application's customized helper could.</summary>
internal sealed class ProfileSessionReflection : ISessionReflection
{
    private readonly Utils.SessionReflection _inner = new();
    private readonly Profile _profile;

    public ProfileSessionReflection(Profile profile)
    {
        _profile = profile;
    }

    public IServiceMetadata ExtractServiceMetadata<TClient>() where TClient : AmazonServiceClient => _inner.ExtractServiceMetadata<TClient>();

    public IServiceMetadata ExtractServiceMetadata(System.Type clientType) => _inner.ExtractServiceMetadata(clientType);

    public ClientConfig CreateClientConfig<TClient>() where TClient : AmazonServiceClient => CreateClientConfig(typeof(TClient));

    public ClientConfig CreateClientConfig(System.Type clientType)
    {
        ClientConfig config = _inner.CreateClientConfig(clientType);
        config.Profile = _profile;

        return config;
    }

    public bool SetForcePathStyle(ClientConfig clientConfig, bool value = true) => _inner.SetForcePathStyle(clientConfig, value);

    public void SetClientRegion(AmazonServiceClient amazonServiceClient, string systemName) => _inner.SetClientRegion(amazonServiceClient, systemName);
}
