namespace LocalStack.Client.Contracts;

/// <summary>The settings of the <c>LocalStack</c> configuration section.</summary>
public interface ILocalStackOptions
{
    /// <summary>Whether registered clients go to the emulator. When false, they are created by the AWS SDK as if this library was not there.</summary>
    bool UseLocalStack { get; }

    /// <summary>The credentials and the region of the clients.</summary>
    SessionOptions Session { get; }

    /// <summary>The address of the emulator.</summary>
    ConfigOptions Config { get; }
}
