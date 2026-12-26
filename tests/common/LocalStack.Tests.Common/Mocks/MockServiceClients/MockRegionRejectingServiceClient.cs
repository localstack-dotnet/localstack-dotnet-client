namespace LocalStack.Tests.Common.Mocks.MockServiceClients;

/// <summary>An off-catalog client whose configuration rejects <see cref="ClientConfig.RegionEndpoint" />, like the SDK's data-plane clients.</summary>
public sealed class MockRegionRejectingServiceClient : AmazonServiceClient, IMockRegionRejectingService
{
    public MockRegionRejectingServiceClient(AWSCredentials credentials, MockRegionRejectingClientConfig clientConfig) : base(credentials, clientConfig)
    {
    }
}
