using Amazon.Runtime.Endpoints;

namespace LocalStack.Tests.Common.Mocks.MockServiceClients;

/// <summary>
/// Mirrors the contract of the SDK's data-plane configurations, for example <c>AmazonIotDataConfig.Validate()</c> in
/// <c>sdk/src/Services/IotData/Custom/AmazonIotDataConfig.Extensions.cs</c> at tag 4.1.10.0: it rejects any
/// <see cref="ClientConfig.RegionEndpoint" /> and requires a <see cref="ClientConfig.ServiceURL" />. It is not in the library's
/// catalog of known services, so detecting it proves that no service list is involved.
/// </summary>
public sealed class MockRegionRejectingClientConfig : ClientConfig
{
    public MockRegionRejectingClientConfig() : base(new MockConfigurationProvider())
    {
        ServiceId = MockServiceMetadata.MockServiceId;
    }

    public override string ServiceVersion => "1.0.0.0";

    public override string UserAgent => InternalSDKUtils.BuildUserAgentString(ServiceVersion);

    public override string RegionEndpointServiceName => "mock-region-rejecting-service";

    public override Endpoint DetermineServiceOperationEndpoint(ServiceOperationEndpointParameters parameters) => new(ServiceURL);

    public override void Validate()
    {
        if (RegionEndpoint != null)
        {
            throw new AmazonClientException("The RegionEndpoint property is not applicable for this client and should not be set.");
        }

        if (string.IsNullOrEmpty(ServiceURL))
        {
            throw new AmazonClientException("No ServiceURL configured");
        }
    }
}
