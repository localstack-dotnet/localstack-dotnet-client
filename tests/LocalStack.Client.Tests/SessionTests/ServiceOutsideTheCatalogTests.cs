using LocalStack.Client.Contracts;

namespace LocalStack.Client.Tests.SessionTests;

/// <summary>A service that the catalog does not know reaches the configured emulator, on every creation path.</summary>
public sealed class ServiceOutsideTheCatalogTests
{
    private const string Host = "fixture-host";
    private const int EdgePort = 4321;

    /// <summary>A Type value, not a literal, so the call exercises the Type overload that the generic one would bypass.</summary>
    private static readonly Type ServiceInterface = typeof(IMockAmazonServiceWithServiceMetadata);

    public static TheoryData<bool, bool> Modes => new() { { false, false }, { false, true }, { true, false } };

    [Theory, MemberData(nameof(Modes))]
    public void Static_Factory_Path_Should_Use_The_Configured_Endpoint(bool useSsl, bool useServiceUrl) =>
        AssertConfiguredEndpoint(session => session.CreateClientByInterface<IMockAmazonServiceWithServiceMetadata>(), useSsl, useServiceUrl);

    [Theory, MemberData(nameof(Modes))]
    public void Interface_Type_Path_Should_Use_The_Configured_Endpoint(bool useSsl, bool useServiceUrl) =>
        AssertConfiguredEndpoint(session => session.CreateClientByInterface(ServiceInterface), useSsl, useServiceUrl);

    [Theory, MemberData(nameof(Modes))]
    public void Implementation_Path_Should_Use_The_Configured_Endpoint(bool useSsl, bool useServiceUrl) =>
        AssertConfiguredEndpoint(session => session.CreateClientByImplementation<MockAmazonServiceWithServiceMetadataClient>(), useSsl, useServiceUrl);

    private static void AssertConfiguredEndpoint(Func<ISession, AmazonServiceClient> create, bool useSsl, bool useServiceUrl)
    {
        var options = new ConfigOptions(Host, useSsl, EdgePort, useServiceUrl);
        var session = SessionStandalone.Init().WithSessionOptions(new SessionOptions(regionName: "eu-central-1")).WithConfigurationOptions(options).Create();
        Assert.Null(new Config(options).GetAwsServiceEndpoint(MockServiceMetadata.MockServiceId));

        using var client = create(session);

        Assert.Equal(!useSsl, client.Config.UseHttp);

        if (useSsl || useServiceUrl)
        {
            Assert.Equal($"{(useSsl ? "https" : "http")}://{Host}:4321/", client.Config.ServiceURL);
            Assert.True(string.IsNullOrEmpty(client.Config.ProxyHost));
            Assert.Equal("eu-central-1", client.Config.AuthenticationRegion);
        }
        else
        {
            Assert.Null(client.Config.ServiceURL);
            Assert.Equal(Host, client.Config.ProxyHost);
            Assert.Equal(EdgePort, client.Config.ProxyPort);
            Assert.Equal("eu-central-1", client.Config.RegionEndpoint.SystemName);
        }
    }
}
