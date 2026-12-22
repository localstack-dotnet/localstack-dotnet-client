using System.Diagnostics.CodeAnalysis;

using Amazon.Runtime.Credentials;

namespace LocalStack.Tests.Common.Mocks.MockServiceClients;

public class MockAmazonServiceWithServiceMetadataClient : AmazonServiceClient, IMockAmazonServiceWithServiceMetadata
{
    // slopwatch-ignore: SW002 The legacy metadata test reads this SDK-shaped field by reflection; remove when that fallback is retired.
    [SuppressMessage("CodeQuality", "S1144:Unused private types or members should be removed", Justification = "SessionReflection reads this SDK-shaped field by name in the legacy fallback.")]
    // slopwatch-ignore: SW002 The legacy metadata test reads this SDK-shaped field by reflection; remove when that fallback is retired.
    [SuppressMessage("Performance", "CA1823:Avoid unused private fields", Justification = "SessionReflection reads this SDK-shaped field by name in the legacy fallback.")]
    private static readonly IServiceMetadata serviceMetadata = new MockServiceMetadata();

    public MockAmazonServiceWithServiceMetadataClient() : base(DefaultAWSCredentialsIdentityResolver.GetCredentials(), MockClientConfig.CreateDefaultMockClientConfig())
    {
    }

    public MockAmazonServiceWithServiceMetadataClient(AWSCredentials credentials, MockClientConfig clientConfig) : base(credentials, clientConfig)
    {
    }

    public MockAmazonServiceWithServiceMetadataClient(string awsAccessKeyId, string awsSecretAccessKey, string awsSessionToken, ClientConfig clientConfig) : base(
        awsAccessKeyId, awsSecretAccessKey, awsSessionToken, clientConfig)
    {
    }

    public MockAmazonServiceWithServiceMetadataClient(string awsAccessKeyId, string awsSecretAccessKey, ClientConfig clientConfig) : base(
        awsAccessKeyId, awsSecretAccessKey, clientConfig)
    {
    }

#if NET8_0_OR_GREATER
    public static ClientConfig CreateDefaultClientConfig()
    {
        return MockClientConfig.CreateDefaultMockClientConfig();
    }

    public static IAmazonService CreateDefaultServiceClient(AWSCredentials awsCredentials, ClientConfig clientConfig)
    {
        return new MockAmazonServiceWithServiceMetadataClient(awsCredentials, (MockClientConfig)clientConfig);
    }
#endif
}
