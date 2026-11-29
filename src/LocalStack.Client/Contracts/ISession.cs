namespace LocalStack.Client.Contracts;

/// <summary>Creates AWS SDK service clients configured for LocalStack, applying the library's endpoint precedence to each client.</summary>
public interface ISession
{
    /// <summary>Creates a client of the given implementation type.</summary>
    /// <param name="useServiceUrl">
    /// When true, a client for which the AWS SDK resolves no standard endpoint setting gets <c>ServiceURL</c> set to its
    /// LocalStack endpoint instead of the proxy. An AWS-standard endpoint wins either way, and the client signs with
    /// <see cref="ISessionOptions.RegionName" /> when one is set. When false, <see cref="ISessionOptions.RegionName" /> must be set.
    /// </param>
    TClient CreateClientByImplementation<TClient>(bool useServiceUrl = false) where TClient : AmazonServiceClient;

    /// <summary>Creates a client of the given implementation type.</summary>
    /// <param name="implType">The AWS SDK service client type.</param>
    /// <param name="useServiceUrl">
    /// When true, a client for which the AWS SDK resolves no standard endpoint setting gets <c>ServiceURL</c> set to its
    /// LocalStack endpoint instead of the proxy. An AWS-standard endpoint wins either way, and the client signs with
    /// <see cref="ISessionOptions.RegionName" /> when one is set. When false, <see cref="ISessionOptions.RegionName" /> must be set.
    /// </param>
    AmazonServiceClient CreateClientByImplementation(Type implType, bool useServiceUrl = false);

    /// <summary>Creates the client that implements the given AWS service interface.</summary>
    /// <param name="useServiceUrl">
    /// When true, a client for which the AWS SDK resolves no standard endpoint setting gets <c>ServiceURL</c> set to its
    /// LocalStack endpoint instead of the proxy. An AWS-standard endpoint wins either way, and the client signs with
    /// <see cref="ISessionOptions.RegionName" /> when one is set. When false, <see cref="ISessionOptions.RegionName" /> must be set.
    /// </param>
    AmazonServiceClient CreateClientByInterface<TClient>(bool useServiceUrl = false) where TClient: IAmazonService;

    /// <summary>Creates the client that implements the given AWS service interface.</summary>
    /// <param name="serviceInterfaceType">The AWS SDK service interface type.</param>
    /// <param name="useServiceUrl">
    /// When true, a client for which the AWS SDK resolves no standard endpoint setting gets <c>ServiceURL</c> set to its
    /// LocalStack endpoint instead of the proxy. An AWS-standard endpoint wins either way, and the client signs with
    /// <see cref="ISessionOptions.RegionName" /> when one is set. When false, <see cref="ISessionOptions.RegionName" /> must be set.
    /// </param>
    AmazonServiceClient CreateClientByInterface(Type serviceInterfaceType, bool useServiceUrl = false);
}