namespace LocalStack.Client.Contracts;

public interface IConfigOptions
{
    string LocalStackHost { get; }

    bool UseSsl { get; }

    int EdgePort { get; }
}
