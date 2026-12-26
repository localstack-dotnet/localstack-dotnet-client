using Amazon.Runtime.Endpoints;

namespace LocalStack.Client.Endpoints;

/// <summary>The region that a request signs for, by the AWS SDK's own rule: its region setter maps a fips name to the base region.</summary>
internal static class SigningRegion
{
    internal static string Normalize(string systemName)
    {
        RegionEndpoint region = RegionEndpoint.GetBySystemName(systemName);
        var probe = new Probe { RegionEndpoint = region };

        return probe.RegionEndpoint.SystemName;
    }

    /// <summary>A configuration of no service, because a service's own configuration may not be constructible here.</summary>
    private sealed class Probe() : ClientConfig(new DefaultConfigurationProvider(new[] { new DefaultConfiguration() }))
    {
        public override string ServiceVersion => string.Empty;

        public override string UserAgent => string.Empty;

        public override string RegionEndpointServiceName => string.Empty;

        public override Endpoint DetermineServiceOperationEndpoint(ServiceOperationEndpointParameters parameters) => throw new NotSupportedException();
    }
}
