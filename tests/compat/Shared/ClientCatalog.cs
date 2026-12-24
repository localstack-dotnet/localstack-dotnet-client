using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Amazon.Runtime;

namespace LocalStack.Client.Compat.Harness;

/// <summary>Finds every AWS SDK service client next to the harness, keyed by its <see cref="ClientConfig.ServiceId" />.</summary>
/// <remarks>
/// Both harnesses reference the same AWS SDK packages, so both build the same map. A cataloged service ID without a client
/// gives the same "no client" observation in both.
/// </remarks>
internal static class ClientCatalog
{
    public static IReadOnlyDictionary<string, ClientTypes> Discover()
    {
        var clients = new SortedDictionary<string, ClientTypes>(StringComparer.Ordinal);
        IEnumerable<string> assemblyFiles = Directory.GetFiles(AppContext.BaseDirectory, "AWSSDK.*.dll").OrderBy(path => path, StringComparer.Ordinal);
        foreach (string assemblyFile in assemblyFiles)
        {
            Assembly assembly = Assembly.Load(AssemblyName.GetAssemblyName(assemblyFile));
            foreach (Type implementation in assembly.GetExportedTypes().Where(IsServiceClient))
            {
                Type configType = ConfigType(implementation);
                var config = (ClientConfig)Activator.CreateInstance(configType)!;
                string interfaceName = "I" + implementation.Name.Remove(implementation.Name.Length - "Client".Length);
                Type? serviceInterface = implementation.GetInterface(interfaceName);
                if (serviceInterface is not null)
                {
                    clients[config.ServiceId] = new ClientTypes(serviceInterface, implementation);
                }
            }
        }

        return clients;
    }

    private static bool IsServiceClient(Type type) =>
        !type.IsAbstract && typeof(AmazonServiceClient).IsAssignableFrom(type) &&
        type.Name.EndsWith("Client", StringComparison.Ordinal) && type.GetConstructors().Any(IsCredentialsAndConfigConstructor);

    private static Type ConfigType(Type implementation) =>
        implementation.GetConstructors().First(IsCredentialsAndConfigConstructor).GetParameters()[1].ParameterType;

    private static bool IsCredentialsAndConfigConstructor(ConstructorInfo constructor)
    {
        ParameterInfo[] parameters = constructor.GetParameters();

        return parameters.Length == 2 && parameters[0].ParameterType == typeof(AWSCredentials) &&
               typeof(ClientConfig).IsAssignableFrom(parameters[1].ParameterType);
    }
}
