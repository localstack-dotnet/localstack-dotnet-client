namespace LocalStack.Client.Contracts;

/// <summary>Builds a session without dependency injection.</summary>
public interface ISessionStandalone
{
    /// <summary>Sets the credentials and the region. Without it, the defaults of <see cref="SessionOptions" /> apply.</summary>
    /// <param name="sessionOptions">The credentials and the region.</param>
    public ISessionStandalone WithSessionOptions(ISessionOptions sessionOptions);

    /// <summary>Sets the address of the emulator. Without it, the defaults of <see cref="ConfigOptions" /> apply.</summary>
    /// <param name="configOptions">The address of the emulator.</param>
    public ISessionStandalone WithConfigurationOptions(IConfigOptions configOptions);

    /// <summary>Creates the session with the options that were set so far.</summary>
    public ISession Create();
}
