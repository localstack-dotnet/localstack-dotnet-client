namespace LocalStack.Client.Contracts;

/// <summary>Says where the emulator listens.</summary>
public interface IConfigOptions
{
    /// <summary>The host name or address of the emulator, without scheme and port.</summary>
    public string LocalStackHost { get; }

    /// <summary>Whether clients use HTTPS. They then connect to the emulator directly, not through the proxy, so it needs a TLS listener.</summary>
    public bool UseSsl { get; }

    /// <summary>The one port on which the emulator serves every AWS service.</summary>
    public int EdgePort { get; }
}
