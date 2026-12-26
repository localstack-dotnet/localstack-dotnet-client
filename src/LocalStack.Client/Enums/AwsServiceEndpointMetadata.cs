namespace LocalStack.Client.Enums;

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

    public string ServiceId { get; }

    public string CliName { get; }

    public string EndPointPattern { get; } = CommonEndpointPattern;

    public AwsService Enum { get; }

    /// <summary>Whether the current AWS SDK for .NET has a client for the service.</summary>
    public AwsServiceLifecycle Lifecycle { get; }

    public static AwsServiceEndpointMetadata? ByName(string name)
    {
        if (name == null)
        {
            throw new ArgumentNullException(nameof(name));
        }

        return All.SingleOrDefault(service => string.Equals(service.ServiceId, name, StringComparison.Ordinal));
    }

    public static AwsServiceEndpointMetadata? ByEnum(AwsService @enum)
    {
        return All.SingleOrDefault(service => service.Enum == @enum);
    }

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

    public override string ToString()
    {
        return $"{ServiceId} - {CliName}";
    }
}
