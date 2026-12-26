namespace LocalStack.Client.Models;

/// <summary>The defaults of <see cref="ConfigOptions" /> and <see cref="SessionOptions" />.</summary>
public static class Constants
{
    /// <summary>A public name of LocalStack that resolves to this machine, also with a service or a bucket in front.</summary>
    public const string LocalStackHost = "localhost.localstack.cloud";

    /// <summary>Clients use HTTP.</summary>
    public const bool UseSsl = false;

    /// <summary>The port on which LocalStack and Floci listen when nothing else is set.</summary>
    public const int EdgePort = 4566;

    /// <summary>An access key ID for the emulator only.</summary>
    public const string AwsAccessKeyId = "accessKey";

    /// <summary>A secret access key for the emulator only.</summary>
    public const string AwsAccessKey = "secretKey";

    /// <summary>A session token for the emulator only.</summary>
    public const string AwsSessionToken = "token";

    /// <summary>The region when none is set.</summary>
    public const string RegionName = "us-east-1";
}
