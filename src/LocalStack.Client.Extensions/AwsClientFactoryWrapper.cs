using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LocalStack.Client.Extensions;

/// <summary>Creates clients with the factory of <c>AWSSDK.Extensions.NETCore.Setup</c>.</summary>
public sealed class AwsClientFactoryWrapper : IAwsClientFactoryWrapper
{
    /// <inheritdoc />
    public AmazonServiceClient CreateServiceClient<TClient>(IServiceProvider provider, AWSOptions? awsOptions) where TClient : IAmazonService =>
        Create<TClient>(provider, awsOptions, null);

    internal static AmazonServiceClient Create<TClient>(IServiceProvider provider, AWSOptions? awsOptions,
        Action<ClientConfig, IServiceProvider>? configAction) where TClient : IAmazonService
    {
        IServiceCollection services = new ServiceDescriptors();

        if (configAction is null)
        {
            services.AddAWSService<TClient>(awsOptions!);
        }
        else
        {
            services.AddAWSService<TClient>(awsOptions!, configAction);
        }
        Func<IServiceProvider, object> factory = services[0].ImplementationFactory ??
            throw new LocalStackClientConfigurationException($"AWS SDK registration did not provide a client factory for {typeof(TClient)}.");

        object serviceInstance;

        try
        {
            serviceInstance = factory(provider);
        }
        catch (Exception exception)
        {
            // Preserve the exception boundary of the former MethodInfo.Invoke call.
            throw new TargetInvocationException(exception);
        }

        return (AmazonServiceClient)serviceInstance;
    }

    // The netstandard2.0 dependency floor exposes IServiceCollection, but not ServiceCollection.
    private sealed class ServiceDescriptors : Collection<ServiceDescriptor>, IServiceCollection
    {
        bool ICollection<ServiceDescriptor>.IsReadOnly => false;
    }
}
