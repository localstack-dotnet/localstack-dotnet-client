using System.ComponentModel;

namespace LocalStack.Client.Contracts;

/// <summary>Creates AWS SDK service clients configured for LocalStack, applying the library's endpoint precedence to each client.</summary>
/// <remarks>
/// Each client uses an AWS-standard endpoint when the AWS SDK resolves one; otherwise the LocalStack endpoint, through an
/// explicit <c>ServiceURL</c> when <see cref="Options.ConfigOptions.UseServiceUrl" /> or <see cref="IConfigOptions.UseSsl" />
/// is on or the client's configuration rejects a
/// region, and through the proxy otherwise. <see cref="ISessionOptions.RegionName" /> must be set unless
/// <see cref="Options.ConfigOptions.UseServiceUrl" /> is on or the hidden 3.0 compatibility overload is called with <c>true</c>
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

    /// <summary>
    /// Exists only for LocalStack.Client.Extensions 3.0.x binaries and will be removed in 4.0.0.
    /// Use <c>LocalStack:Config:UseServiceUrl</c> instead.
    /// </summary>
    // slopwatch-ignore: SW002 Exact 3.0 signature kept so LocalStack.Client.Extensions 3.0.x binaries bind; the parameterless overload still wins for 3.1 callers. Removed in 4.0.0.
    [SuppressMessage("Usage", "S3427: Method overloads with default parameter values should not overlap",
                     Justification = "Exact 3.0 signature kept so LocalStack.Client.Extensions 3.0.x binaries bind; the parameterless overload still wins for 3.1 callers. Removed in 4.0.0.")]
    // slopwatch-ignore: SW002 Binary-compatibility shim for LocalStack.Client.Extensions 3.0.x; removal is scheduled for 4.0.0 on the roadmap.
    [SuppressMessage("Major Code Smell", "S1133: Deprecated code should be removed",
                     Justification = "Binary-compatibility shim for LocalStack.Client.Extensions 3.0.x; removal is scheduled for 4.0.0 on the roadmap.")]
    [Obsolete("Kept only so LocalStack.Client.Extensions 3.0.x binaries keep working; removed in 4.0.0. Use LocalStack:Config:UseServiceUrl instead.")]
    [EditorBrowsable(EditorBrowsableState.Never)]
    public AmazonServiceClient CreateClientByInterface<TClient>(bool useServiceUrl = false) where TClient : IAmazonService;

    /// <summary>Creates the client that implements the given AWS service interface.</summary>
    /// <param name="serviceInterfaceType">The AWS SDK service interface type.</param>
    public AmazonServiceClient CreateClientByInterface(Type serviceInterfaceType);
}
