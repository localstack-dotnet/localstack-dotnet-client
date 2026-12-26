#if NET10_0_OR_GREATER
namespace LocalStack.Tests.Common.Mocks.MockServiceClients;

public interface IMockThrowingFactoryAmazonService : IAmazonService
{
    public static InvalidOperationException Failure { get; } = new("fixture static factory failure");

    static ClientConfig IAmazonService.CreateDefaultClientConfig() => MockClientConfig.CreateDefaultMockClientConfig();

    static IAmazonService IAmazonService.CreateDefaultServiceClient(AWSCredentials awsCredentials, ClientConfig clientConfig) => throw Failure;
}
#endif
