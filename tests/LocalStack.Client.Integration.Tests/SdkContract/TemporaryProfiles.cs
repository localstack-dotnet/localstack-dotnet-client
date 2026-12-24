using System.IO;

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>Temporary shared config files, deleted on dispose.</summary>
internal sealed class TemporaryProfiles : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "localstack-sdk-contract-" + Guid.NewGuid().ToString("N"));

    public TemporaryProfiles()
    {
        Directory.CreateDirectory(_directory);
    }

    /// <summary>Writes one profile named <paramref name="name" /> with <paramref name="body" /> and returns it.</summary>
    public Profile Write(string body, string name = "contract") => Profiles($"[profile {name}]\n{body}\n")(name);

    /// <summary>Writes a whole config file and returns a lookup of its profiles by name.</summary>
    public Func<string, Profile> Profiles(string configText)
    {
        // The SDK treats the profile location as a credentials file and reads profile settings from the sibling config file.
        string directory = Path.Combine(_directory, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string credentials = Path.Combine(directory, "credentials");
        File.WriteAllText(credentials, string.Empty);
        File.WriteAllText(Path.Combine(directory, "config"), configText);

        return name => new Profile(name, credentials);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
