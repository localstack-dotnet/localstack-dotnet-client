using Amazon.Runtime;

namespace LocalStack.Client.Functional.Tests.Fixtures;

/// <summary>
/// Proves offline that the SDK's process-wide proxy settings cannot open the egress guard. They change what
/// <c>ProxyHost</c> and <c>ProxyPort</c> read for every client but give the transport no proxy, so this class runs alone.
/// </summary>
[Collection(nameof(FixtureEnvironmentCollectionDefinition))]
public sealed class EmulatorEgressGuardGlobalProxyTests
{
    [Fact]
    public void Global_Proxy_Settings_Should_Not_Count_As_The_Transport_Proxy()
    {
        EmulatorEgressGuard.Allow(new Uri("http://emulator-a:4566/"));
        string? host = AWSConfigs.ProxyConfig.Host;
        int? port = AWSConfigs.ProxyConfig.Port;
        try
        {
            AWSConfigs.ProxyConfig.Host = "emulator-a";
            AWSConfigs.ProxyConfig.Port = 4566;
            var config = new AmazonSimpleNotificationServiceConfig();

            Assert.Equal("emulator-a", config.ProxyHost);
            Assert.Null(config.GetWebProxy());
            Assert.Throws<EgressBlockedException>(() => EmulatorEgressGuardTests.Decide(config, new Uri("http://sns.ap-southeast-1.amazonaws.com/")));
        }
        finally
        {
            AWSConfigs.ProxyConfig.Host = host;
            AWSConfigs.ProxyConfig.Port = port;
        }
    }
}
