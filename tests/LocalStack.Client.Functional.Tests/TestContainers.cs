using DotNet.Testcontainers.Containers;

namespace LocalStack.Client.Functional.Tests;

internal static class TestContainers
{
    public static LocalStackBuilder LocalStackBuilder(string image, string? authToken = null)
    {
        var builder = new LocalStackBuilder(image)
                                      .WithName($"functional-localstack-{Guid.NewGuid():N}")
                                      .WithEnvironment("DOCKER_HOST", "unix:///var/run/docker.sock")
                                      .WithEnvironment("DEBUG", "1")
                                      .WithEnvironment("LS_LOG", "trace-internal")
                                      .WithPortBinding(4566, assignRandomHostPort: true)
                                      .WithCleanUp(true);

        if (authToken is not null)
        {
            builder = builder.WithEnvironment(TestConstants.LocalStackAuthTokenVariable, authToken);
        }

        return builder;
    }

    /// <summary>Writes the log of an emulator beside the test report, so that a test that failed in CI can be read from both sides.</summary>
    /// <remarks>Never for a container that got the auth token: CI publishes the file, and nobody can promise that no form of the token stands in it.</remarks>
    public static async Task SaveLogAsync(IContainer container)
    {
        if (container.State == TestcontainersStates.Undefined)
        {
            return;
        }

        (string output, string errors) = await container.GetLogsAsync().ConfigureAwait(false);
        // The program runs in bin/<configuration>/<framework> of its project, and CI uploads TestResults of each project.
        string results = Path.GetFullPath("../../../TestResults", AppContext.BaseDirectory);
        Directory.CreateDirectory(results);
        await File.WriteAllTextAsync(Path.Combine(results, $"{container.Name.TrimStart('/')}.log"), output + errors).ConfigureAwait(false);
    }
}
