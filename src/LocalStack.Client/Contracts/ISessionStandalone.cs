namespace LocalStack.Client.Contracts;

public interface ISessionStandalone
{
    public ISessionStandalone WithSessionOptions(ISessionOptions sessionOptions);

    public ISessionStandalone WithConfigurationOptions(IConfigOptions configOptions);

    public ISession Create();
}
