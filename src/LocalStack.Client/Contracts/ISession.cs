namespace LocalStack.Client.Contracts;

/// <summary>Creates AWS SDK service clients configured for LocalStack, applying the library's endpoint precedence to each client.</summary>
/// <remarks>
/// Each client uses an AWS-standard endpoint when the AWS SDK resolves one; otherwise the LocalStack endpoint, through an
/// explicit <c>ServiceURL</c> when <see cref="Options.ConfigOptions.UseServiceUrl" /> or <see cref="IConfigOptions.UseSsl" />
/// is on or the client's configuration rejects a region, and through the proxy otherwise.
/// <see cref="ISessionOptions.RegionName" /> must be set unless <see cref="Options.ConfigOptions.UseServiceUrl" /> is on
/// (<see cref="IConfigOptions.UseSsl" /> alone is not enough); an explicit endpoint signs for that region when it is set.
/// </remarks>
public interface ISession
{
    /// <summary>Creates a client of the given implementation type.</summary>
    public TClient CreateClientByImplementation<TClient>() where TClient : AmazonServiceClient;

    /// <summary>Creates a client of the given implementation type.</summary>
    /// <param name="implType">The AWS SDK service client type.</param>
    public AmazonServiceClient CreateClientByImplementation(Type implType);

    /// <summary>Creates the client that implements the given AWS service interface.</summary>
    public AmazonServiceClient CreateClientByInterface<TClient>() where TClient : IAmazonService;

    /// <summary>Creates the client that implements the given AWS service interface.</summary>
    /// <param name="serviceInterfaceType">The AWS SDK service interface type.</param>
    public AmazonServiceClient CreateClientByInterface(Type serviceInterfaceType);
}
