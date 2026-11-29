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
    public ConfigOptions(string localStackHost = Constants.LocalStackHost, bool useSsl = Constants.UseSsl, bool useLegacyPorts = Constants.UseLegacyPorts,
                         int edgePort = Constants.EdgePort)
    {
        LocalStackHost = localStackHost;
        UseSsl = useSsl;
        UseLegacyPorts = useLegacyPorts;
        EdgePort = edgePort;
    }

    /// <summary>Creates the options with every setting given, including <see cref="UseServiceUrl" />.</summary>
    public ConfigOptions(string localStackHost, bool useSsl, bool useLegacyPorts, int edgePort, bool useServiceUrl)
        : this(localStackHost, useSsl, useLegacyPorts, edgePort)
    {
        UseServiceUrl = useServiceUrl;
    }

    public string LocalStackHost { get; private set; } = Constants.LocalStackHost;

    public bool UseSsl { get; private set;} = Constants.UseSsl;

    public bool UseLegacyPorts { get; private set;} = Constants.UseLegacyPorts;

    public int EdgePort { get; private set;} = Constants.EdgePort;

    /// <summary>
    /// When true, every client the session builds for which the AWS SDK resolves no standard endpoint setting gets an explicit
    /// <c>ServiceURL</c> for its LocalStack endpoint instead of the proxy. Bound from <c>LocalStack:Config:UseServiceUrl</c>.
    /// The default is false.
    /// </summary>
    public bool UseServiceUrl { get; private set; }

    // Extensions calls this through InternalsVisibleTo, so its signature stays as 3.0 shipped it; see ApplyServiceUrl.
    internal void ApplyConfiguration(string? localStackHost = null, bool? useSsl = null, bool? useLegacyPorts = null, int? edgePort = null)
    {
        LocalStackHost = localStackHost ?? LocalStackHost;
        UseSsl = useSsl ?? UseSsl;
        UseLegacyPorts = useLegacyPorts ?? UseLegacyPorts;
        EdgePort = edgePort ?? EdgePort;
    }

    // A separate member, not a new ApplyConfiguration parameter, so an Extensions 3.0 binary still finds the 3.0 signature.
    internal void ApplyServiceUrl(bool? useServiceUrl)
    {
        UseServiceUrl = useServiceUrl ?? UseServiceUrl;
    }
}
