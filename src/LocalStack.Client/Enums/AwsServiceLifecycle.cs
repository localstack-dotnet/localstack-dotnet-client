namespace LocalStack.Client.Enums;

/// <summary>Whether the AWS SDK for .NET still has a client for a service.</summary>
public enum AwsServiceLifecycle
{
    /// <summary>The current AWS SDK for .NET has a client for the service.</summary>
    Active = 0,

    /// <summary>The current AWS SDK for .NET has no client for the service. The last package that had one still works with this library.</summary>
    RemovedFromAwsSdk = 1,
}
