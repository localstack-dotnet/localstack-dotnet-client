namespace LocalStack.Client.Contracts;

public interface ILocalStackOptions
{
    public bool UseLocalStack { get; }

    public SessionOptions Session { get; }

    public ConfigOptions Config { get; }
}
