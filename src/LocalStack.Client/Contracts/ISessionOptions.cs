namespace LocalStack.Client.Contracts;

public interface ISessionOptions
{
    public string AwsAccessKeyId { get; }

    public string AwsAccessKey { get; }

    public string AwsSessionToken { get; }

    public string RegionName { get; }
}
