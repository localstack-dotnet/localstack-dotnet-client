namespace LocalStack.Client.Options;

/// <summary>The credentials and the region of the clients, bound from <c>LocalStack:Session</c>.</summary>
#if NET8_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.NonPublicProperties)]
#endif
public class SessionOptions : ISessionOptions
{
    /// <summary>Uses the values of <see cref="Constants" />.</summary>
    public SessionOptions()
    {
    }

    /// <summary>Uses the given credentials and region.</summary>
    /// <param name="awsAccessKeyId">The access key ID.</param>
    /// <param name="awsAccessKey">The secret access key.</param>
    /// <param name="awsSessionToken">The session token.</param>
    /// <param name="regionName">The region, such as <c>eu-central-1</c>.</param>
    [SuppressMessage("Usage", "S3427: Method overloads with default parameter values should not overlap",
                     Justification = "The default constructor need for ConfigureOptions")]
    public SessionOptions(string awsAccessKeyId = Constants.AwsAccessKeyId, string awsAccessKey = Constants.AwsAccessKey,
                          string awsSessionToken = Constants.AwsSessionToken, string regionName = Constants.RegionName)
    {
        AwsAccessKeyId = awsAccessKeyId;
        AwsAccessKey = awsAccessKey;
        AwsSessionToken = awsSessionToken;
        RegionName = regionName;
    }

    /// <inheritdoc />
    public string AwsAccessKeyId { get; private set; } = Constants.AwsAccessKeyId;

    /// <inheritdoc />
    public string AwsAccessKey { get; private set; } = Constants.AwsAccessKey;

    /// <inheritdoc />
    public string AwsSessionToken { get; private set; } = Constants.AwsSessionToken;

    /// <inheritdoc />
    public string RegionName { get; private set; } = Constants.RegionName;

    internal void ApplyConfiguration(string? awsAccessKeyId = null, string? awsAccessKey = null, string? awsSessionToken = null, string? regionName = null)
    {
        AwsAccessKeyId = awsAccessKeyId ?? AwsAccessKeyId;
        AwsAccessKey = awsAccessKey ?? AwsAccessKey;
        AwsSessionToken = awsSessionToken ?? AwsSessionToken;
        RegionName = regionName ?? RegionName;
    }
}
