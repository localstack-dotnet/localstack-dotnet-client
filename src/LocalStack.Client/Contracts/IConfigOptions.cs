namespace LocalStack.Client.Contracts;

/// <summary>Says where the emulator listens.</summary>
public interface IConfigOptions
{
    /// <summary>The host name or address of the emulator, without scheme and port.</summary>
    string LocalStackHost { get; }

    /// <summary>Whether clients use HTTPS. They then connect to the emulator directly, not through the proxy, so it needs a TLS listener.</summary>
    bool UseSsl { get; }

    /// <summary>The one port on which the emulator serves every AWS service.</summary>
    int EdgePort { get; }
}
