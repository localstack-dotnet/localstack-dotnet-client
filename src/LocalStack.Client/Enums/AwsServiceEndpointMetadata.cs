namespace LocalStack.Client.Enums;

/// <summary>How the AWS SDK and the AWS CLI name one service of the list.</summary>
public partial class AwsServiceEndpointMetadata
{
    private const string CommonEndpointPattern = "{0}://{1}:{2}";

    private AwsServiceEndpointMetadata(string serviceId, string cliName, AwsService @enum, AwsServiceLifecycle lifecycle)
    {
        ServiceId = serviceId;
        CliName = cliName;
        Enum = @enum;
        Lifecycle = lifecycle;
    }

    /// <summary>The service ID of the AWS SDK, such as <c>DynamoDB</c>.</summary>
    public string ServiceId { get; }

    /// <summary>The name of the service in the AWS CLI, such as <c>dynamodb</c>.</summary>
    public string CliName { get; }

    /// <summary>The format of the URL: <c>{0}</c> is the scheme, <c>{1}</c> the host and <c>{2}</c> the port.</summary>
    public string EndPointPattern { get; } = CommonEndpointPattern;

    /// <summary>The same service as an enum member.</summary>
    public AwsService Enum { get; }

    /// <summary>Whether the current AWS SDK for .NET has a client for the service.</summary>
    public AwsServiceLifecycle Lifecycle { get; }

    /// <summary>Finds a service by its service ID, or returns null.</summary>
    /// <param name="name">The service ID of the AWS SDK, not the CLI name. It is matched exactly.</param>
    public static AwsServiceEndpointMetadata? ByName(string name)
    {
        if (name == null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        return All.SingleOrDefault(service => string.Equals(service.ServiceId, name, StringComparison.Ordinal));
    }

    /// <summary>Finds a service by its enum member, or returns null.</summary>
    /// <param name="enum">The enum member.</param>
    public static AwsServiceEndpointMetadata? ByEnum(AwsService @enum)
    {
        return All.SingleOrDefault(service => service.Enum == @enum);
    }

    /// <summary>Makes the URL at which an emulator serves this service.</summary>
    /// <param name="proto">The scheme, <c>http</c> or <c>https</c>.</param>
    /// <param name="host">The host name or address.</param>
    /// <param name="port">The port. Null means <see cref="Constants.EdgePort" />.</param>
    public Uri GetServiceUrl(string proto, string host, int? port = null) => CreateServiceUrl(proto, host, port ?? Constants.EdgePort, EndPointPattern);

    internal static Uri CreateServiceUrl(string proto, string host, int port, string pattern = CommonEndpointPattern)
    {
        if (string.IsNullOrWhiteSpace(proto))
        {
            throw new ArgumentNullException(nameof(proto));
        }

        if (string.IsNullOrWhiteSpace(host))
        {
            throw new ArgumentNullException(nameof(host));
        }

        string uriString = string.Format(CultureInfo.CurrentCulture, pattern, proto, host, port);

        return new Uri(uriString);
    }

    /// <summary>Returns the service ID and the CLI name.</summary>
    public override string ToString()
    {
        return $"{ServiceId} - {CliName}";
    }
}
