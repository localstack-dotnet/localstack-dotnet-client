namespace LocalStack.Client.Contracts;

public interface IConfigOptions
{
    public string LocalStackHost { get; }

    public bool UseSsl { get; }

    public int EdgePort { get; }
}
