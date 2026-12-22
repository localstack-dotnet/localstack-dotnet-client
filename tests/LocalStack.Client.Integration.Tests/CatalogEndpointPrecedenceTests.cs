using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using LocalStack.Client.Integration.Tests.SdkContract;
using Type = System.Type;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// Creates every cataloged SDK client the test project references, offline and without process environment variables, with
/// the HTTP proxy default and with <c>UseSsl</c>, crossing <c>UseServiceUrl</c> and a profile endpoint.
/// </summary>
/// <remarks>
/// A client whose configuration rejects <c>RegionEndpoint</c> (the SDK's data-plane clients) must get an explicit endpoint
/// in every scenario and must keep an AWS-standard endpoint without a region. Other clients keep <c>RegionEndpoint</c>
/// in proxy mode and with an AWS-standard endpoint.
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class CatalogEndpointPrecedenceTests : IDisposable
{
    private readonly ProcessEnvironmentScope _environment = ProcessEnvironmentScope.ForEndpointTests();
    private const string ProfileEndpoint = "http://b-host:4566/";

    /// <summary>Written out independently of the library's detection.</summary>
    private static readonly HashSet<string> RegionRejectingServiceIds = [with(StringComparer.Ordinal), "IoT Data Plane", "IoT Jobs Data Plane", "MediaStore Data"];

    private readonly string _profileDirectory = Path.Combine(Path.GetTempPath(), "localstack-catalog-precedence-" + Guid.NewGuid().ToString("N"));

    public CatalogEndpointPrecedenceTests()
    {
        Directory.CreateDirectory(_profileDirectory);
    }

    public static TheoryData<bool, bool, bool> Scenarios => new()
    {
        { false, false, false },
        { false, false, true },
        { true, false, true },
        { false, true, true },
        { true, true, true },
    };

    public void Dispose()
    {
        _environment.Dispose();
        Directory.Delete(_profileDirectory, recursive: true);
    }

    [Fact]
    public void Catalog_Clients_That_Reject_RegionEndpoint_Should_Be_The_Known_Data_Plane_Clients()
    {
        // If AWS adds a service with this contract, this names it; the library needs no change for it.
        List<string> rejecting = [.. CatalogClients().Select(client => client.ServiceId).Where(RejectsRegionEndpoint).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal)];

        Assert.Equal(RegionRejectingServiceIds.OrderBy(id => id, StringComparer.Ordinal), rejecting, StringComparer.Ordinal);
    }

    [Theory, MemberData(nameof(Scenarios))]
    public void Every_Catalog_Client_Should_Follow_The_Endpoint_Precedence(bool serviceUrlSetting, bool standardEndpoint, bool useSsl)
    {
        var config = new Config(new ConfigOptions(Constants.LocalStackHost, useSsl, Constants.EdgePort, serviceUrlSetting));
        var profile = WriteProfile(standardEndpoint ? "endpoint_url = http://b-host:4566" : string.Empty);
        var session = new Session(new SessionOptions("fixture-id", "fixture-secret", "fixture-token", AssertAmazonClient.TestAwsRegion), config,
            new ProfileSessionReflection(profile));
        var failures = new List<string>();
        var checkedClients = 0;

        foreach ((var clientType, var serviceId) in CatalogClients())
        {
            checkedClients++;
            var failure = Check(session, config, clientType, serviceId, serviceUrlSetting, standardEndpoint);
            if (failure is not null)
            {
                failures.Add($"{clientType.Name} ({serviceId}): {failure}");
            }
        }

        Assert.True(checkedClients > 100, $"Only {checkedClients.ToString(CultureInfo.InvariantCulture)} catalog clients were found.");
        Assert.True(failures.Count == 0, $"{failures.Count.ToString(CultureInfo.InvariantCulture)} of {checkedClients.ToString(CultureInfo.InvariantCulture)} clients broke the precedence:\n" + string.Join("\n", failures));
    }

    private static string? Check(Session session, Config config, Type clientType, string serviceId, bool serviceUrlSetting, bool standardEndpoint)
    {
        AmazonServiceClient client;
        try
        {
            client = session.CreateClientByImplementation(clientType);
        }
        catch (Exception exception) when (exception is AmazonClientException or TargetInvocationException)
        {
            return $"creation failed: {(exception.InnerException ?? exception).Message}";
        }

        using (client)
        {
            var clientConfig = client.Config;
            var rejecting = RegionRejectingServiceIds.Contains(serviceId);
            var expectedUrl = standardEndpoint ? ProfileEndpoint : config.GetAwsServiceEndpoint(serviceId)!.ServiceUrl.AbsoluteUri;
            var explicitEndpoint = standardEndpoint || serviceUrlSetting || config.GetConfigOptions().UseSsl || rejecting;
            var observed = $"ServiceURL={clientConfig.ServiceURL ?? "<null>"}, ProxyHost={clientConfig.ProxyHost ?? "<null>"}, " +
                              $"RegionEndpoint={clientConfig.RegionEndpoint?.SystemName ?? "<null>"}, AuthenticationRegion={clientConfig.AuthenticationRegion ?? "<null>"}";

            if (!explicitEndpoint)
            {
                return clientConfig.ServiceURL is null && !string.IsNullOrEmpty(clientConfig.ProxyHost) &&
                       string.Equals(clientConfig.RegionEndpoint?.SystemName, AssertAmazonClient.TestAwsRegion, StringComparison.Ordinal)
                    ? null
                    : "expected the proxy and RegionEndpoint; observed " + observed;
            }

            // An AWS-standard endpoint keeps RegionEndpoint on clients that accept it. Assigning a service URL clears it.
            var expectedRegionEndpoint = standardEndpoint && !rejecting ? AssertAmazonClient.TestAwsRegion : null;
            var matches = string.Equals(clientConfig.ServiceURL, expectedUrl, StringComparison.Ordinal) && string.IsNullOrEmpty(clientConfig.ProxyHost) &&
                           string.Equals(clientConfig.AuthenticationRegion, AssertAmazonClient.TestAwsRegion, StringComparison.Ordinal) &&
                           string.Equals(clientConfig.RegionEndpoint?.SystemName, expectedRegionEndpoint, StringComparison.Ordinal);

            return matches ? null : $"expected ServiceURL {expectedUrl}, no proxy, RegionEndpoint {expectedRegionEndpoint ?? "<null>"}; observed {observed}";
        }
    }

    private static bool RejectsRegionEndpoint(string serviceId)
    {
        (var clientType, _) = CatalogClients().First(client => string.Equals(client.ServiceId, serviceId, StringComparison.Ordinal));
        var config = new Utils.SessionReflection().CreateClientConfig(clientType);
        config.RegionEndpoint = RegionEndpoint.EUCentral1;
        try
        {
            config.Validate();
            return false;
        }
        catch (AmazonClientException)
        {
            return true;
        }
    }

    private static List<(Type ClientType, string ServiceId)> CatalogClients()
    {
        var catalog = new Config(new ConfigOptions());
        var reflection = new Utils.SessionReflection();
        var clients = new List<(Type, string)>();
        foreach (var file in Directory.EnumerateFiles(AppContext.BaseDirectory, "AWSSDK.*.dll"))
        {
            var assembly = Assembly.Load(AssemblyName.GetAssemblyName(file));
            foreach (var type in assembly.GetExportedTypes().Where(type => !type.IsAbstract && typeof(AmazonServiceClient).IsAssignableFrom(type)))
            {
                var serviceId = reflection.CreateClientConfig(type).ServiceId;
                if (catalog.GetAwsServiceEndpoint(serviceId) is not null)
                {
                    clients.Add((type, serviceId));
                }
            }
        }

        return clients;
    }

    private Profile WriteProfile(string body)
    {
        // The SDK treats the profile location as a credentials file and reads profile settings from the sibling config file.
        var credentials = Path.Combine(_profileDirectory, "credentials");
        File.WriteAllText(credentials, string.Empty);
        File.WriteAllText(Path.Combine(_profileDirectory, "config"), "[profile p3]\n" + body + "\n");

        return new Profile("p3", credentials);
    }
}
