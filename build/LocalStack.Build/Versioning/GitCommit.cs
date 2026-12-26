using System.ComponentModel;
using System.Globalization;

namespace LocalStack.Build.Versioning;

/// <summary>Names the commit that a package is built from.</summary>
internal sealed class GitCommit(ICakeContext context)
{
    /// <summary>Returns the short SHA, or the time of day when git gives none, which it warns about.</summary>
    public string ReadShortSha()
    {
        var settings = new ProcessSettings { Arguments = "rev-parse --short HEAD", RedirectStandardOutput = true };

        try
        {
            int exitCode = context.StartProcess("git", settings, out IEnumerable<string> output);
            string commitSha = string.Concat(output).Trim();

            if (exitCode == 0 && commitSha.Length > 0)
            {
                return DevelopmentVersion.ToIdentifier(commitSha);
            }

            context.Warning($"'git rev-parse --short HEAD' exited with code {exitCode} and no usable output; " +
                            "the package version will carry a timestamp instead of the commit SHA.");
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
        {
            context.Warning($"Failed to get git commit SHA: {exception.Message}");
        }

        var timeOfDay = DateTime.UtcNow.ToString("HHmmss", CultureInfo.InvariantCulture);

        return DevelopmentVersion.ToIdentifier(timeOfDay);
    }
}
