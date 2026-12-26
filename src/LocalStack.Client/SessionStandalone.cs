namespace LocalStack.Client;

/// <summary>Builds a session without dependency injection. Start with <see cref="Init" />.</summary>
public class SessionStandalone : ISessionStandalone
{
    private ISessionOptions? _sessionOptions;
    private IConfigOptions? _configOptions;

    private SessionStandalone()
    {
    }

    /// <inheritdoc />
    public ISessionStandalone WithSessionOptions(ISessionOptions sessionOptions)
    {
        _sessionOptions = sessionOptions;

        return this;
    }

    /// <inheritdoc />
    public ISessionStandalone WithConfigurationOptions(IConfigOptions configOptions)
    {
        _configOptions = configOptions;

        return this;
    }

    /// <inheritdoc />
    public ISession Create()
    {
        ISessionOptions sessionOptions = _sessionOptions ?? new SessionOptions();
        IConfig config = new Config(_configOptions ?? new ConfigOptions());
        ISessionReflection sessionReflection = new SessionReflection();

        return new Session(sessionOptions, config, sessionReflection);
    }

    /// <summary>Starts a new session with the default options.</summary>
    public static ISessionStandalone Init()
    {
        return new SessionStandalone();
    }
}