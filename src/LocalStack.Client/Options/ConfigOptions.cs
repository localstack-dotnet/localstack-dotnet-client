namespace LocalStack.Client.Options;

#if NET8_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.NonPublicProperties)]
#endif
public class ConfigOptions : IConfigOptions
{
    public ConfigOptions()
    {
    }

    [SuppressMessage("Usage", "S3427: Method overloads with default parameter values should not overlap",
                     Justification = "The default constructor need for ConfigureOptions")]
    public ConfigOptions(string localStackHost = Constants.LocalStackHost, bool useSsl = Constants.UseSsl,
                         int edgePort = Constants.EdgePort, bool useServiceUrl = false)
    {
        LocalStackHost = localStackHost;
        UseSsl = useSsl;
        EdgePort = edgePort;
        UseServiceUrl = useServiceUrl;
    }

    public string LocalStackHost { get; private set; } = Constants.LocalStackHost;

    public bool UseSsl { get; private set;} = Constants.UseSsl;

    public int EdgePort { get; private set;} = Constants.EdgePort;

    /// <summary>
    /// When true, every client the session builds for which the AWS SDK resolves no standard endpoint setting gets an explicit
    /// <c>ServiceURL</c> for its LocalStack endpoint instead of the proxy. Bound from <c>LocalStack:Config:UseServiceUrl</c>.
    /// The default is false.
    /// </summary>
    public bool UseServiceUrl { get; private set; }

    internal void ApplyConfiguration(string? localStackHost = null, bool? useSsl = null, int? edgePort = null, bool? useServiceUrl = null)
    {
        LocalStackHost = localStackHost ?? LocalStackHost;
        UseSsl = useSsl ?? UseSsl;
        EdgePort = edgePort ?? EdgePort;
        UseServiceUrl = useServiceUrl ?? UseServiceUrl;
    }
}
