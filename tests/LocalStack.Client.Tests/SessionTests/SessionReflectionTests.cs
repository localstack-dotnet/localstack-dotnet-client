namespace LocalStack.Client.Tests.SessionTests;

public class SessionReflectionTests
{
#if NET10_0_OR_GREATER
    [Fact]
    public void SessionReflection_Should_Return_Private_Field_Metadata_And_Apply_Config_Effects_For_Registered_Clients()
    {
        Type clientType = typeof(MetadataClient);
        Assert.True(GeneratedClientRegistry.TryGetClient(clientType, out GeneratedClientRegistry.ClientEntry? entry));
        Assert.Same(MetadataClient.MetadataValue, entry.Metadata());
        var reflection = new SessionReflection();
        Assert.Same(MetadataClient.MetadataValue, reflection.ExtractServiceMetadata<MetadataClient>());
        Assert.Same(MetadataClient.MetadataValue, reflection.ExtractServiceMetadata(clientType));
        var config = Assert.IsType<StyleConfig>(reflection.CreateClientConfig<MetadataClient>());
        Assert.IsType<StyleConfig>(reflection.CreateClientConfig(clientType));
        Assert.True(GeneratedClientRegistry.TryGetConfig(typeof(StyleConfig), out GeneratedClientRegistry.ConfigEntry? configEntry));
        Assert.NotNull(configEntry.Style);
        Assert.True(configEntry.PlainRegion);
        Assert.False(config.ForcePathStyle);
        Assert.True(reflection.SetForcePathStyle(config));
        Assert.True(config.ForcePathStyle);
        var credentials = new BasicAWSCredentials("fixture-id", "fixture-secret");
        using AmazonServiceClient client = Assert.IsType<MetadataClient>(entry.Create(credentials, config));
        Assert.Same(config, client.Config);
        // The mock configuration has a ServiceURL, which a region change keeps; only the signing region moves.
        reflection.SetClientRegion(client, "eu-west-2");
        Assert.False(string.IsNullOrEmpty(config.ServiceURL));
        Assert.Equal("eu-west-2", config.AuthenticationRegion);
        Assert.Null(config.RegionEndpoint);

        // Without one, the generated plain-region path sets RegionEndpoint.
        config.ServiceURL = null;
        reflection.SetClientRegion(client, "eu-west-2");
        Assert.Equal("eu-west-2", config.RegionEndpoint?.SystemName);
    }

    internal sealed class StyleConfig : MockClientConfig
    {
        public bool ForcePathStyle { get; set; }
    }

    internal sealed class MetadataClient : AmazonServiceClient
    {
        private static readonly IServiceMetadata serviceMetadata = new MockServiceMetadata();
        public static IServiceMetadata MetadataValue => serviceMetadata;
        public MetadataClient(AWSCredentials credentials, StyleConfig clientConfig) : base(credentials, clientConfig) { }
    }
#endif

    private sealed class NullMetadataClient : MockAmazonServiceClient
    {
        private static IServiceMetadata? serviceMetadata;

        public static IServiceMetadata? ResetServiceMetadata()
        {
            serviceMetadata = null;
            return serviceMetadata;
        }
    }

    [Fact]
    public void ExtractServiceMetadata_Should_Reject_Null_Private_Service_Metadata()
    {
        var sessionReflection = new SessionReflection();

        using var client = new NullMetadataClient();
        Assert.Null(NullMetadataClient.ResetServiceMetadata());
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => sessionReflection.ExtractServiceMetadata(client.GetType()));
        Assert.Equal($"Service metadata is null for service type {typeof(NullMetadataClient)}", exception.Message);
    }

    [Fact]
    public void SetForcePathStyle_Should_Return_False_If_Given_ClientConfig_Does_Not_Have_ForcePathStyle()
    {
        var sessionReflection = new SessionReflection();
        var mockClientConfig = MockClientConfig.CreateDefaultMockClientConfig();

        bool set = sessionReflection.SetForcePathStyle(mockClientConfig, true);

        Assert.False(set);
    }
}
