using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Amazon;
using Amazon.Extensions.NETCore.Setup;
using Amazon.Runtime;
using Amazon.Runtime.Internal;
using LocalStack.Client.Contracts;
using LocalStack.Client.Enums;
using LocalStack.Client.Extensions;
using LocalStack.Client.Models;
using LocalStack.Client.Options;
using LocalStack.Client.Utils;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace LocalStack.Client.Compat.Harness;

/// <summary>
/// Maps a scenario onto one library version's public API. This is the only file whose code differs between the harnesses:
/// <c>LOCALSTACK_CLIENT_V30</c> selects 3.0's <c>useServiceUrl</c> parameter, otherwise 3.1's <c>UseServiceUrl</c> setting.
/// </summary>
internal static class LibraryAdapter
{
    private static readonly MethodInfo ByInterfaceMethod = typeof(SessionClients).GetMethod(nameof(SessionClients.ByInterface), Type.EmptyTypes)!;
    private static readonly MethodInfo ByDependencyInjectionMethod = typeof(LibraryAdapter).GetMethod(nameof(CreateByDependencyInjection))!;

    /// <summary>The service IDs of the library's own catalog.</summary>
    public static IEnumerable<string> CatalogServiceIds => AwsServiceEndpointMetadata.All.Select(metadata => metadata.ServiceId);

    public static AmazonServiceClient CreateClient(Scenario scenario, ClientTypes types) => scenario.Path switch
    {
        CreationPaths.Interface => Invoke(ByInterfaceMethod, types.ServiceInterface, SessionClientsFor(scenario, new SessionReflection()), []),
        CreationPaths.Standalone => Invoke(ByInterfaceMethod, types.ServiceInterface, StandaloneClientsFor(scenario), []),
        CreationPaths.InterfaceType => SessionClientsFor(scenario, new SessionReflection()).ByInterface(types.ServiceInterface),
        CreationPaths.Implementation => SessionClientsFor(scenario, new SessionReflection()).ByImplementation(types.Implementation),
        CreationPaths.InjectedReflection => SessionClientsFor(scenario, new PresetServiceUrlReflection()).ByInterface(types.ServiceInterface),
        CreationPaths.DependencyInjection => Invoke(ByDependencyInjectionMethod, types.ServiceInterface, null, [scenario, true]),
        CreationPaths.AwsFactory => Invoke(ByDependencyInjectionMethod, types.ServiceInterface, null, [scenario, false]),
        _ => throw new NotSupportedException($"Unknown creation path {scenario.Path}."),
    };

    public static void ChangeClientRegion(AmazonServiceClient client, string regionName) => new SessionReflection().SetClientRegion(client, regionName);

    public static void AddMetadata(IDictionary<string, string> observations, string serviceId)
    {
        AwsServiceEndpointMetadata? metadata = AwsServiceEndpointMetadata.ByName(serviceId);
        observations["metadata.cliName"] = metadata?.CliName ?? Observation.None;
        observations["metadata.enum"] = metadata is null
            ? Observation.None
            : string.Format(CultureInfo.InvariantCulture, "{0}={1}", metadata.Enum, (int)metadata.Enum);
    }

    private static AmazonServiceClient Invoke(MethodInfo method, Type serviceInterface, object? target, object[] arguments)
    {
        try
        {
            return (AmazonServiceClient)method.MakeGenericMethod(serviceInterface).Invoke(target, arguments)!;
        }
        catch (TargetInvocationException exception) when (exception.InnerException is not null)
        {
            // Rethrow what the library threw, not the harness's own reflection wrapper.
            ExceptionDispatchInfo.Capture(exception.InnerException).Throw();
            throw;
        }
    }

    private static SessionOptions CreateSessionOptions(Scenario scenario) =>
        new(Constants.AwsAccessKeyId, Constants.AwsAccessKey, Constants.AwsSessionToken, scenario.RegionName);

    // Public only so the reflection that closes it over a service interface needs no accessibility bypass.
    public static AmazonServiceClient CreateByDependencyInjection<TService>(Scenario scenario, bool useLocalStack) where TService : IAmazonService
    {
        var settings = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["LocalStack:UseLocalStack"] = useLocalStack ? "true" : "false",
            ["LocalStack:Session:RegionName"] = scenario.RegionName,
            ["LocalStack:Config:UseSsl"] = scenario.UseSsl ? "true" : "false",
            ["LocalStack:Config:UseLegacyPorts"] = scenario.UseLegacyPorts,
        };
#if !LOCALSTACK_CLIENT_V30
        if (scenario.UseServiceUrl)
        {
            settings["LocalStack:Config:UseServiceUrl"] = "true";
        }
#endif
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        services.AddLocalStack(configuration);
        if (!useLocalStack)
        {
            // AWS's own factory gets explicit fake credentials, so it never looks for real ones.
            services.AddDefaultAwsOptions(new AWSOptions
            {
                Credentials = new BasicAWSCredentials(Constants.AwsAccessKeyId, Constants.AwsAccessKey),
                Region = string.IsNullOrEmpty(scenario.RegionName) ? null : RegionEndpoint.GetBySystemName(scenario.RegionName),
            });
        }

#if LOCALSTACK_CLIENT_V30
        services.AddAwsService<TService>(useServiceUrl: scenario.UseServiceUrl);
#else
        services.AddAwsService<TService>();
#endif
        // The provider is not disposed: that would dispose the singleton client the scenario still observes.
        ServiceProvider provider = services.BuildServiceProvider();

        return (AmazonServiceClient)(object)provider.GetRequiredService<TService>();
    }

    private static SessionClients SessionClientsFor(Scenario scenario, ISessionReflection reflection)
    {
        var session = new Session(CreateSessionOptions(scenario), new Config(CreateConfigOptions(scenario)), reflection);
#if LOCALSTACK_CLIENT_V30
        return new SessionClients(session, scenario.UseServiceUrl);
#else
        return new SessionClients(session);
#endif
    }

    private static SessionClients StandaloneClientsFor(Scenario scenario)
    {
        ISession session = SessionStandalone.Init().WithSessionOptions(CreateSessionOptions(scenario)).WithConfigurationOptions(CreateConfigOptions(scenario)).Create();
#if LOCALSTACK_CLIENT_V30
        return new SessionClients(session, scenario.UseServiceUrl);
#else
        return new SessionClients(session);
#endif
    }

#if LOCALSTACK_CLIENT_V30
    private static ConfigOptions CreateConfigOptions(Scenario scenario) =>
        new(Constants.LocalStackHost, scenario.UseSsl, scenario.LegacyPortsFlag, Constants.EdgePort);

    /// <summary>3.0: the mode is a parameter of every creation call.</summary>
    private sealed class SessionClients(ISession session, bool useServiceUrl)
    {
        public AmazonServiceClient ByInterface<TService>() where TService : IAmazonService => session.CreateClientByInterface<TService>(useServiceUrl);

        public AmazonServiceClient ByInterface(Type serviceInterface) => session.CreateClientByInterface(serviceInterface, useServiceUrl);

        public AmazonServiceClient ByImplementation(Type implementation) => session.CreateClientByImplementation(implementation, useServiceUrl);
    }
#else
    private static ConfigOptions CreateConfigOptions(Scenario scenario) =>
        new(Constants.LocalStackHost, scenario.UseSsl, scenario.LegacyPortsFlag, Constants.EdgePort, scenario.UseServiceUrl);

    /// <summary>3.1: the mode is in the session's <see cref="ConfigOptions" />.</summary>
    private sealed class SessionClients(ISession session)
    {
        public AmazonServiceClient ByInterface<TService>() where TService : IAmazonService => session.CreateClientByInterface<TService>();

        public AmazonServiceClient ByInterface(Type serviceInterface) => session.CreateClientByInterface(serviceInterface);

        public AmazonServiceClient ByImplementation(Type implementation) => session.CreateClientByImplementation(implementation);
    }
#endif

    /// <summary>A custom reflection that presets <c>ServiceURL</c> on every new configuration (behavior table B18).</summary>
    private sealed class PresetServiceUrlReflection : ISessionReflection
    {
        private readonly SessionReflection _inner = new();

        public IServiceMetadata ExtractServiceMetadata<TClient>() where TClient : AmazonServiceClient => _inner.ExtractServiceMetadata<TClient>();

        public IServiceMetadata ExtractServiceMetadata(Type clientType) => _inner.ExtractServiceMetadata(clientType);

        public ClientConfig CreateClientConfig<TClient>() where TClient : AmazonServiceClient => Preset(_inner.CreateClientConfig<TClient>());

        public ClientConfig CreateClientConfig(Type clientType) => Preset(_inner.CreateClientConfig(clientType));

        public bool SetForcePathStyle(ClientConfig clientConfig, bool value = true) => _inner.SetForcePathStyle(clientConfig, value);

        public void SetClientRegion(AmazonServiceClient amazonServiceClient, string systemName) => _inner.SetClientRegion(amazonServiceClient, systemName);

        private static ClientConfig Preset(ClientConfig config)
        {
            config.ServiceURL = new UriBuilder(Uri.UriSchemeHttp, "preset.invalid", 4599).Uri.AbsoluteUri;

            return config;
        }
    }
}
