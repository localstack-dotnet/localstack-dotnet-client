namespace LocalStack.Client.Functional.Tests.Fixtures;

// slopwatch-ignore: SW002 xUnit discovers only public test classes.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "xUnit requires public test classes for discovery.")]
[Collection(nameof(FixtureEnvironmentCollectionDefinition))]
public sealed class FixtureConfigurationTests
{
    [Fact]
    public void Fixture_Connection_Settings_Should_Override_The_Environment()
    {
        var overrides = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["LocalStack__UseLocalStack"] = "false",
            ["LocalStack__Config__LocalStackHost"] = "remote.invalid",
            ["LocalStack__Config__EdgePort"] = "1",
            ["LocalStack__Config__UseSsl"] = "true",
            ["LocalStack__Config__UseLegacyPorts"] = "true",
            ["LocalStack__Session__AwsAccessKeyId"] = "ambient-key",
            ["LocalStack__Session__AwsAccessKey"] = "ambient-secret",
            ["LocalStack__Session__AwsSessionToken"] = "ambient-token",
            ["LocalStack__Session__RegionName"] = "us-west-2",
        };
        Dictionary<string, string?> previous = overrides.Keys.ToDictionary(
            key => key, Environment.GetEnvironmentVariable, StringComparer.Ordinal);

        try
        {
            foreach (KeyValuePair<string, string> item in overrides)
            {
                Environment.SetEnvironmentVariable(item.Key, item.Value);
            }

            IConfiguration configuration = TestFixture.CreateConfigureAppConfiguration(
                TestConstants.LocalStackConfig, new Uri("http://127.0.0.1:12345")).Build();

            Assert.Equal("12345", configuration["LocalStack:Config:EdgePort"]);
            Assert.Equal("true", configuration["LocalStack:UseLocalStack"], ignoreCase: true);
            Assert.Equal("127.0.0.1", configuration["LocalStack:Config:LocalStackHost"]);
            Assert.Equal("false", configuration["LocalStack:Config:UseSsl"], ignoreCase: true);
            Assert.Equal("false", configuration["LocalStack:Config:UseLegacyPorts"], ignoreCase: true);
            Assert.Equal("my-AwsAccessKeyId", configuration["LocalStack:Session:AwsAccessKeyId"]);
            Assert.Equal("my-AwsAccessKey", configuration["LocalStack:Session:AwsAccessKey"]);
            Assert.Equal("my-AwsSessionToken", configuration["LocalStack:Session:AwsSessionToken"]);
            Assert.Equal("eu-central-1", configuration["LocalStack:Session:RegionName"]);
        }
        finally
        {
            foreach (KeyValuePair<string, string?> item in previous)
            {
                Environment.SetEnvironmentVariable(item.Key, item.Value);
            }
        }
    }
}
