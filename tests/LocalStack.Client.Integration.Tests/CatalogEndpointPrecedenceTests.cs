using Type = System.Type;
using System.Collections.Generic;
using System.IO;
using LocalStack.Client.Integration.Tests.SdkContract;
using System.Linq;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// Creates every cataloged SDK client the test project references, offline and without process environment variables, in four
/// scenarios: the proxy default, the <c>UseServiceUrl</c> setting, an AWS-standard endpoint from a profile, and both together.
/// </summary>
/// <remarks>
/// A client whose configuration rejects <c>RegionEndpoint</c> (the SDK's data-plane clients) must get an explicit endpoint
/// in every scenario and must keep an AWS-standard endpoint without a region; every other client keeps
/// <c>RegionEndpoint</c> set to the region.
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class CatalogEndpointPrecedenceTests : IDisposable
{
    // A set AWS_CONFIG_FILE would make the SDK read it instead of the config file beside the profile location; the scope
    // clears it and every other variable that moves an endpoint or region, and restores them without reading them out.
    private static readonly string[] IsolatedVariables =
    [
        "AWS_CONFIG_FILE", "AWS_SHARED_CREDENTIALS_FILE", "AWS_PROFILE", "AWS_REGION", "AWS_DEFAULT_REGION", "AWS_ENDPOINT_URL", "AWS_ENDPOINT_URL_S3",
        "AWS_ENDPOINT_URL_SNS", "AWS_IGNORE_CONFIGURED_ENDPOINT_URLS", "AWS_USE_FIPS_ENDPOINT", "AWS_USE_DUALSTACK_ENDPOINT", "AWS_EC2_METADATA_DISABLED",
    ];

    private readonly ProcessEnvironmentScope _environment = new(IsolatedVariables);
    private const string ProfileEndpoint = "http://b-host:4566/";

    // Written out independently of the library's detection.
    private static readonly HashSet<string> RegionRejectingServiceIds = new(StringComparer.Ordinal) { "IoT Data Plane", "IoT Jobs Data Plane", "MediaStore Data" };

    private readonly string _profileDirectory = Path.Combine(Path.GetTempPath(), "localstack-catalog-precedence-" + Guid.NewGuid().ToString("N"));

    public CatalogEndpointPrecedenceTests()
    {
        Environment.SetEnvironmentVariable("AWS_EC2_METADATA_DISABLED", "true");
        Directory.CreateDirectory(_profileDirectory);
    }

    public static TheoryData<bool, bool> Scenarios => new() { { false, false }, { true, false }, { false, true }, { true, true } };

    public void Dispose()
    {
        _environment.Dispose();
        Directory.Delete(_profileDirectory, recursive: true);
    }

    [Fact]
    public void Catalog_Clients_That_Reject_RegionEndpoint_Should_Be_The_Known_Data_Plane_Clients()
    {
        // If AWS adds a service with this contract, this names it; the library needs no change for it.
        List<string> rejecting = CatalogClients().Select(client => client.ServiceId).Where(RejectsRegionEndpoint).Distinct(StringComparer.Ordinal)
                                                 .OrderBy(id => id, StringComparer.Ordinal).ToList();

        Assert.Equal(RegionRejectingServiceIds.OrderBy(id => id, StringComparer.Ordinal), rejecting, StringComparer.Ordinal);
    }

    [Theory, MemberData(nameof(Scenarios))]
    public void Every_Catalog_Client_Should_Follow_The_Endpoint_Precedence(bool serviceUrlSetting, bool standardEndpoint)
    {
        var config = new Config(serviceUrlSetting ? AssertAmazonClient.ServiceUrlSettingOptions() : new ConfigOptions(useSsl: AssertAmazonClient.UseSsl));
        Profile profile = WriteProfile(standardEndpoint ? "endpoint_url = http://b-host:4566" : string.Empty);
        var session = new Session(new SessionOptions("fixture-id", "fixture-secret", "fixture-token", AssertAmazonClient.TestAwsRegion), config,
            new ProfileSessionReflection(profile));
        var failures = new List<string>();
        int checkedClients = 0;

        foreach ((Type clientType, string serviceId) in CatalogClients())
        {
            checkedClients++;
            string? failure = Check(session, config, clientType, serviceId, serviceUrlSetting, standardEndpoint);
            if (failure is not null)
            {
                failures.Add($"{clientType.Name} ({serviceId}): {failure}");
            }
        }

        Assert.True(checkedClients > 100, $"Only {checkedClients} catalog clients were found.");
        Assert.True(failures.Count == 0, $"{failures.Count} of {checkedClients} clients broke the precedence:\n" + string.Join("\n", failures));
    }

    private static string? Check(Session session, Config config, Type clientType, string serviceId, bool serviceUrlSetting, bool standardEndpoint)
    {
        AmazonServiceClient client;
        try
        {
            client = session.CreateClientByImplementation(clientType);
        }
        catch (Exception exception) when (exception is AmazonClientException or System.Reflection.TargetInvocationException)
        {
            return $"creation failed: {(exception.InnerException ?? exception).Message}";
        }

        using (client)
        {
            IClientConfig clientConfig = client.Config;
            bool rejecting = RegionRejectingServiceIds.Contains(serviceId);
            string expectedUrl = standardEndpoint ? ProfileEndpoint : config.GetAwsServiceEndpoint(serviceId)!.ServiceUrl.AbsoluteUri;
            bool explicitEndpoint = standardEndpoint || serviceUrlSetting || rejecting;
            string observed = $"ServiceURL={clientConfig.ServiceURL ?? "<null>"}, ProxyHost={clientConfig.ProxyHost ?? "<null>"}, " +
                              $"RegionEndpoint={clientConfig.RegionEndpoint?.SystemName ?? "<null>"}, AuthenticationRegion={clientConfig.AuthenticationRegion ?? "<null>"}";

            if (!explicitEndpoint)
            {
                return clientConfig.ServiceURL is null && !string.IsNullOrEmpty(clientConfig.ProxyHost) &&
                       string.Equals(clientConfig.RegionEndpoint?.SystemName, AssertAmazonClient.TestAwsRegion, StringComparison.Ordinal)
                    ? null
                    : "expected the proxy and RegionEndpoint; observed " + observed;
            }

            // A standard endpoint keeps RegionEndpoint, except for a client that rejects it; the setting's service URL clears it.
            string? expectedRegionEndpoint = standardEndpoint && !rejecting ? AssertAmazonClient.TestAwsRegion : null;
            bool matches = string.Equals(clientConfig.ServiceURL, expectedUrl, StringComparison.Ordinal) && string.IsNullOrEmpty(clientConfig.ProxyHost) &&
                           string.Equals(clientConfig.AuthenticationRegion, AssertAmazonClient.TestAwsRegion, StringComparison.Ordinal) &&
                           string.Equals(clientConfig.RegionEndpoint?.SystemName, expectedRegionEndpoint, StringComparison.Ordinal);

            return matches ? null : $"expected ServiceURL {expectedUrl}, no proxy, RegionEndpoint {expectedRegionEndpoint ?? "<null>"}; observed {observed}";
        }
    }

    private static bool RejectsRegionEndpoint(string serviceId)
    {
        (Type clientType, _) = CatalogClients().First(client => string.Equals(client.ServiceId, serviceId, StringComparison.Ordinal));
        ClientConfig config = new Utils.SessionReflection().CreateClientConfig(clientType);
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
        foreach (string file in Directory.EnumerateFiles(AppContext.BaseDirectory, "AWSSDK.*.dll"))
        {
            System.Reflection.Assembly assembly = System.Reflection.Assembly.Load(System.Reflection.AssemblyName.GetAssemblyName(file));
            foreach (Type type in assembly.GetExportedTypes().Where(type => !type.IsAbstract && typeof(AmazonServiceClient).IsAssignableFrom(type)))
            {
                string serviceId = reflection.CreateClientConfig(type).ServiceId;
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
        string credentials = Path.Combine(_profileDirectory, "credentials");
        File.WriteAllText(credentials, string.Empty);
        File.WriteAllText(Path.Combine(_profileDirectory, "config"), "[profile p3]\n" + body + "\n");

        return new Profile("p3", credentials);
    }
}
