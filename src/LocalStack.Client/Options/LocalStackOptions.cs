namespace LocalStack.Client.Options;

#if NET8_0_OR_GREATER
[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.NonPublicProperties)]
#endif
public class LocalStackOptions : ILocalStackOptions
{
    public LocalStackOptions()
    {
        UseLocalStack = false;
        Session = new SessionOptions();
        Config = new ConfigOptions();
    }

    public LocalStackOptions(bool useLocalStack, SessionOptions sessionOptions, ConfigOptions configOptions)
    {
        UseLocalStack = useLocalStack;
        Session = sessionOptions;
        Config = configOptions;
    }

    public bool UseLocalStack { get; private set; }

    public SessionOptions Session { get; private set; }

    public ConfigOptions Config { get; private set; }

    // Extensions calls this through InternalsVisibleTo, so its signature stays as 3.0 shipped it.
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
