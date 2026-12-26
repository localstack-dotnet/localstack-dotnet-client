namespace LocalStack.Client.Options;

/// <summary>The settings of the <c>LocalStack</c> configuration section.</summary>
#if NET8_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.NonPublicProperties)]
#endif
public class LocalStackOptions : ILocalStackOptions
{
    /// <summary>Leaves the emulator off, with the default options for the case that it is switched on.</summary>
    public LocalStackOptions()
    {
        UseLocalStack = false;
        Session = new SessionOptions();
        Config = new ConfigOptions();
    }

    /// <summary>Uses the given settings.</summary>
    /// <param name="useLocalStack">Whether registered clients go to the emulator.</param>
    /// <param name="sessionOptions">The credentials and the region of the clients.</param>
    /// <param name="configOptions">The address of the emulator.</param>
    public LocalStackOptions(bool useLocalStack, SessionOptions sessionOptions, ConfigOptions configOptions)
    {
        UseLocalStack = useLocalStack;
        Session = sessionOptions;
        Config = configOptions;
    }

    /// <inheritdoc />
    public bool UseLocalStack { get; private set; }

    /// <inheritdoc />
    public SessionOptions Session { get; private set; }

    /// <inheritdoc />
    public ConfigOptions Config { get; private set; }

    internal void ApplyConfiguration(bool? useLocalStack = null, SessionOptions? session = null, ConfigOptions? config = null)
    {
        if (useLocalStack.HasValue)
        {
            UseLocalStack = useLocalStack.Value;
        }

        Session = session ?? Session;
        Config = config ?? Config;
    }
}
