namespace LocalStack.Client.Contracts;

/// <summary>The credentials and the region that every client of a session uses.</summary>
/// <remarks>They are for the emulator. A profile, an environment variable or a role of the machine never replaces them.</remarks>
public interface ISessionOptions
{
    /// <summary>The access key ID.</summary>
    public string AwsAccessKeyId { get; }

    /// <summary>The secret access key.</summary>
    public string AwsAccessKey { get; }

    /// <summary>The session token.</summary>
    public string AwsSessionToken { get; }

    /// <summary>The region, such as <c>eu-central-1</c>, in which clients create resources and for which they sign requests.</summary>
    public string RegionName { get; }
}
