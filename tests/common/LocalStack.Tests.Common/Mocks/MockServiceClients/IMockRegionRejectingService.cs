namespace LocalStack.Tests.Common.Mocks.MockServiceClients;

/// <summary>A service interface for <see cref="MockRegionRejectingServiceClient" />, found by the interface naming convention.</summary>
public interface IMockRegionRejectingService : IDisposable, IAmazonService
{
#if NET8_0_OR_GREATER
#pragma warning disable CA1033
    static ClientConfig IAmazonService.CreateDefaultClientConfig() => new MockRegionRejectingClientConfig();

    static IAmazonService IAmazonService.CreateDefaultServiceClient(AWSCredentials awsCredentials, ClientConfig clientConfig) =>
        new MockRegionRejectingServiceClient(awsCredentials, (MockRegionRejectingClientConfig)clientConfig);
#pragma warning restore CA1033
#endif
}
