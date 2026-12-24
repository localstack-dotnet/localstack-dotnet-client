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
}
