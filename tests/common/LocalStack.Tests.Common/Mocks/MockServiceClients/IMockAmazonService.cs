namespace LocalStack.Tests.Common.Mocks.MockServiceClients;

public interface IMockAmazonService : IDisposable, IAmazonService
{
#if NET8_0_OR_GREATER
    static ClientConfig IAmazonService.CreateDefaultClientConfig() => MockClientConfig.CreateDefaultMockClientConfig();

    static IAmazonService IAmazonService.CreateDefaultServiceClient(AWSCredentials awsCredentials, ClientConfig clientConfig)
    {
        return new MockAmazonServiceClient(awsCredentials, (MockClientConfig)clientConfig);
    }
#endif
}
