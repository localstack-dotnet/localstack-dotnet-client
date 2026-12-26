using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace LocalStack.Build.Versioning;

/// <summary>Names the commit that a package is built from.</summary>
internal sealed class GitCommit(ICakeContext context)
{
    /// <summary>Returns the short SHA, or the time of day when git gives none, which it warns about.</summary>
    // slopwatch-ignore: SW002 Developer and CI Git installations have different paths; the build uses the git executable selected by the runner.
    [SuppressMessage("Security", "S4036:Use an absolute path for this command",
                     Justification = "Build tooling deliberately resolves git from PATH; the absolute location differs per developer machine and CI image.")]
    public string ReadShortSha()
    {
        try
        {
            // Cake's StartProcess returned exit code 0 with an empty output here, so the process is read directly.
            var startInfo = new ProcessStartInfo("git", "rev-parse --short HEAD")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            using Process? process = Process.Start(startInfo);

            if (process != null)
            {
                string commitSha = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();

                if (process.ExitCode == 0 && !string.IsNullOrEmpty(commitSha))
                {
                    return DevelopmentVersion.ToIdentifier(commitSha);
                }

                context.Warning($"'git rev-parse --short HEAD' exited with code {process.ExitCode} and no usable output; " +
                                "the package version will carry a timestamp instead of the commit SHA.");
            }
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
        {
            context.Warning($"Failed to get git commit SHA: {ex.Message}");
        }

        var timeOfDay = DateTime.UtcNow.ToString("HHmmss", CultureInfo.InvariantCulture);

        return DevelopmentVersion.ToIdentifier(timeOfDay);
    }
}
