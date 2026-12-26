
namespace LocalStack.Tests.Common.Mocks.MockServiceClients;

public sealed class MockAmazonServiceClient : AmazonServiceClient, IMockAmazonService
{
    public MockAmazonServiceClient() : base(new MockCredentials(), new MockClientConfig(new MockConfigurationProvider()))
    {
    }

    public MockAmazonServiceClient(AWSCredentials credentials, MockClientConfig clientConfig) : base(credentials, clientConfig)
    {
    }

    public MockAmazonServiceClient(string awsAccessKeyId, string awsSecretAccessKey, string awsSessionToken, ClientConfig clientConfig) : base(
        awsAccessKeyId, awsSecretAccessKey, awsSessionToken, clientConfig)
    {
    }

    public MockAmazonServiceClient(string awsAccessKeyId, string awsSecretAccessKey, ClientConfig clientConfig) : base(
        awsAccessKeyId, awsSecretAccessKey, clientConfig)
    {
    }

    /// <summary>
    /// AWSSDK.Core &gt;= 4.0.100 stores constructor-supplied credentials in ExplicitAWSCredentials.
    /// Older versions assigned them to Config.DefaultAWSCredentials, which is now left null.
    /// </summary>
    public AWSCredentials AwsCredentials => ExplicitAWSCredentials;

#if NET8_0_OR_GREATER
    public static ClientConfig CreateDefaultClientConfig()
    {
        return MockClientConfig.CreateDefaultMockClientConfig();
    }

    public static IAmazonService CreateDefaultServiceClient(AWSCredentials awsCredentials, ClientConfig clientConfig)
    {
        return new MockAmazonServiceClient(awsCredentials, (MockClientConfig)clientConfig);
    }
#endif
}
