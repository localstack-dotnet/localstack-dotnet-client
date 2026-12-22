namespace LocalStack.Client.Tests.ConfigTests;

public class ConfigOptionsTests
{
    [Fact]
    public void ConfigOptions_Should_Have_The_Same_Defaults_From_Both_Constructors()
    {
        // One argument selects the constructor with optional parameters; two different ones leave no default untested.
        Assert.All(new[] { new ConfigOptions(), new ConfigOptions(Constants.LocalStackHost), new ConfigOptions(useSsl: Constants.UseSsl) }, configOptions =>
        {
            Assert.Equal(Constants.LocalStackHost, configOptions.LocalStackHost);
            Assert.Equal(Constants.UseSsl, configOptions.UseSsl);
            Assert.Equal(Constants.EdgePort, configOptions.EdgePort);
            Assert.False(configOptions.UseServiceUrl);
        });
    }
}
