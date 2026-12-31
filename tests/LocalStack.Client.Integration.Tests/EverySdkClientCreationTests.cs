using System.Collections.Generic;
using System.IO;
using System.Linq;
using LocalStack.Client.Enums;
using LocalStack.Client.Integration.Tests.SdkContract;
using Type = System.Type;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// Creates the SDK client of every service in the list, offline, on each creation path of <see cref="Session" />, with the
/// HTTP proxy default and with <c>UseSsl</c>, crossing <c>UseServiceUrl</c> and an AWS-standard endpoint. A service in the
/// list without a referenced SDK package fails the test, unless AWS removed its client.
/// </summary>
/// <remarks>
/// The session uses the default <see cref="ISessionReflection" />, because any other one keeps the generic interface path
/// away from the SDK's static factory on net10 and later.
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class EverySdkClientCreationTests : IDisposable
{
    private const string StandardEndpoint = "http://b-host:4566/";

    /// <summary>Written out independently of the library's detection.</summary>
    private static readonly HashSet<string> RegionRejectingServiceIds = [with(StringComparer.Ordinal), "IoT Data Plane", "IoT Jobs Data Plane", "MediaStore Data"];

    private readonly RegionTestEnvironment _environment = new();

    public static TheoryData<string, bool, bool, bool> Scenarios
    {
        get
        {
            var scenarios = new TheoryData<string, bool, bool, bool>();
            foreach (var path in new[] { CreationPath.Interface, CreationPath.InterfaceType, CreationPath.ImplementationType })
            {
                scenarios.Add(path, false, false, false);
                scenarios.Add(path, false, false, true);
                scenarios.Add(path, true, false, true);
                scenarios.Add(path, false, true, true);
                scenarios.Add(path, true, true, true);
            }

            return scenarios;
        }
    }

    public void Dispose() => _environment.Dispose();

    [Theory, MemberData(nameof(Scenarios))]
    public void Every_Referenced_Sdk_Client_Should_Follow_The_Endpoint_Precedence_On_Every_Creation_Path(string path, bool serviceUrlSetting, bool standardEndpoint, bool useSsl)
    {
        if (standardEndpoint)
        {
            RegionTestEnvironment.Set("AWS_ENDPOINT_URL", StandardEndpoint);
        }

        var session = new Session(new SessionOptions("fixture-id", "fixture-secret", "fixture-token", AssertAmazonClient.TestAwsRegion),
            new Config(new ConfigOptions(Constants.LocalStackHost, useSsl, Constants.EdgePort, serviceUrlSetting)), new Utils.SessionReflection());
        var clientTypes = SdkClientTypes();
        var failures = new List<string>();

        foreach (var clientType in clientTypes)
        {
            var failure = Check(session, path, clientType, serviceUrlSetting, standardEndpoint, useSsl);

            if (failure is not null)
            {
                failures.Add($"{clientType.Name}: {failure}");
            }
        }

        var reflection = new Utils.SessionReflection();
        var clientServiceIds = new HashSet<string>(clientTypes.Select(type => reflection.ExtractServiceMetadata(type).ServiceId), StringComparer.Ordinal);
        string[] withoutClient =
        [
            .. AwsServiceEndpointMetadata.All
                .Where(service => service.Lifecycle == AwsServiceLifecycle.Active && !clientServiceIds.Contains(service.ServiceId))
                .Select(service => service.ServiceId),
        ];

        Assert.Empty(withoutClient);
        Assert.True(failures.Count == 0, $"{failures.Count} of {clientTypes.Count} clients broke the precedence:\n" + string.Join(Environment.NewLine, failures));
    }

    private static string? Check(Session session, string path, Type clientType, bool serviceUrlSetting, bool standardEndpoint, bool useSsl)
    {
        AmazonServiceClient? created = null;
        var failure = Record.Exception(() => created = Create(session, path, clientType));

        if (created is null)
        {
            return $"creation failed: {failure?.GetBaseException().Message}";
        }

        using var client = created;

        return CheckForm(client, clientType, useSsl) ?? CheckRoute((ClientConfig)client.Config, serviceUrlSetting, standardEndpoint, useSsl);
    }

    private static string? CheckForm(AmazonServiceClient client, Type clientType, bool useSsl)
    {
        var clientConfig = (ClientConfig)client.Config;
        var pathStyle = clientConfig.GetType().GetProperty("ForcePathStyle")?.GetValue(clientConfig) is null or true;

        return client.GetType() == clientType && clientConfig.UseHttp != useSsl && pathStyle
            ? null
            : $"expected {clientType.Name}, UseHttp={!useSsl} and path style where the client has it; " +
              $"observed {client.GetType().Name} with {Describe(clientConfig)}, path style {pathStyle}";
    }

    private static string? CheckRoute(ClientConfig clientConfig, bool serviceUrlSetting, bool standardEndpoint, bool useSsl)
    {
        var rejecting = RegionRejectingServiceIds.Contains(clientConfig.ServiceId);

        if (!standardEndpoint && !serviceUrlSetting && !useSsl && !rejecting)
        {
            return clientConfig.ServiceURL is null && string.Equals(clientConfig.ProxyHost, Constants.LocalStackHost, StringComparison.Ordinal) &&
                   clientConfig.ProxyPort == Constants.EdgePort &&
                   string.Equals(clientConfig.RegionEndpoint?.SystemName, AssertAmazonClient.TestAwsRegion, StringComparison.Ordinal)
                ? null
                : "expected the proxy and RegionEndpoint; observed " + Describe(clientConfig);
        }

        var scheme = useSsl ? "https" : "http";
        var expectedUrl = standardEndpoint ? StandardEndpoint : $"{scheme}://{Constants.LocalStackHost}:{Constants.EdgePort}/";
        // An AWS-standard endpoint keeps RegionEndpoint on clients that accept it. Assigning a service URL clears it.
        var expectedRegionEndpoint = standardEndpoint && !rejecting ? AssertAmazonClient.TestAwsRegion : null;
        var matches = string.Equals(clientConfig.ServiceURL, expectedUrl, StringComparison.Ordinal) && string.IsNullOrEmpty(clientConfig.ProxyHost) &&
                      string.Equals(clientConfig.AuthenticationRegion, AssertAmazonClient.TestAwsRegion, StringComparison.Ordinal) &&
                      string.Equals(clientConfig.RegionEndpoint?.SystemName, expectedRegionEndpoint, StringComparison.Ordinal);

        return matches
            ? null
            : $"expected ServiceURL {expectedUrl}, no proxy, RegionEndpoint {expectedRegionEndpoint ?? "<null>"}; observed {Describe(clientConfig)}";
    }

    private static string Describe(ClientConfig clientConfig) =>
        $"ServiceURL={clientConfig.ServiceURL ?? "<null>"}, UseHttp={clientConfig.UseHttp}, Proxy={clientConfig.ProxyHost ?? "<null>"}:{clientConfig.ProxyPort}, " +
        $"RegionEndpoint={clientConfig.RegionEndpoint?.SystemName ?? "<null>"}, AuthenticationRegion={clientConfig.AuthenticationRegion ?? "<null>"}";

    private static AmazonServiceClient Create(Session session, string path, Type clientType)
    {
        if (string.Equals(path, CreationPath.ImplementationType, StringComparison.Ordinal))
        {
            return session.CreateClientByImplementation(clientType);
        }

        var serviceInterface = clientType.GetInterfaces().Single(type => type != typeof(IAmazonService) && typeof(IAmazonService).IsAssignableFrom(type));

        if (string.Equals(path, CreationPath.InterfaceType, StringComparison.Ordinal))
        {
            return session.CreateClientByInterface(serviceInterface);
        }

        var generic = typeof(Session).GetMethods().Single(method => method is { Name: nameof(Session.CreateClientByInterface), IsGenericMethodDefinition: true } &&
                                                                            method.GetParameters().Length == 0);
        return (AmazonServiceClient)generic.MakeGenericMethod(serviceInterface).Invoke(session, null)!;
    }

    private static List<Type> SdkClientTypes() =>
        [.. Directory.EnumerateFiles(AppContext.BaseDirectory, "AWSSDK.*.dll")
                 .SelectMany(file => Assembly.Load(AssemblyName.GetAssemblyName(file)).GetExportedTypes())
                 .Where(type => !type.IsAbstract && typeof(AmazonServiceClient).IsAssignableFrom(type))];

    /// <summary>The library creation path a row uses.</summary>
    private static class CreationPath
    {
        public const string Interface = "CreateClientByInterface<T> (static factory on net10+)";
        public const string InterfaceType = "CreateClientByInterface(Type)";
        public const string ImplementationType = "CreateClientByImplementation(Type)";
    }
}
