namespace LocalStack.Client.Extensions.Tests;

public sealed class RegistrationCallbackTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Aws_Callback_Should_Match_Setup_In_The_Resolving_Scope(bool keyed, bool tryAdd)
    {
        var options = new AWSOptions { Credentials = new AnonymousAWSCredentials(), Region = RegionEndpoint.EUWest1 };
        var local = Services(useLocalStack: false);
        var aws = new ServiceCollection();
        IServiceProvider? seen = null;
        void Configure(ClientConfig config, IServiceProvider provider)
        {
            Assert.Equal(options.Region, config.RegionEndpoint);
            seen = provider;
            config.Timeout = TimeSpan.FromSeconds(29);
            config.MaxErrorRetry = 9;
        }

        Register(local, keyed, tryAdd, options, Configure);

        if (keyed)
        {
            aws.AddKeyedAWSService<IAmazonS3>("key", options, Configure, ServiceLifetime.Scoped);
        }
        else
        {
            aws.AddAWSService<IAmazonS3>(options, Configure, ServiceLifetime.Scoped);
        }
        using var official = aws.BuildServiceProvider();
        using var actual = local.BuildServiceProvider();
        using var scope = actual.CreateScope();
        var expected = Resolve(official, keyed);
        var client = Resolve(scope.ServiceProvider, keyed);
        Assert.Same(scope.ServiceProvider, seen);
        Assert.Same(client, Resolve(scope.ServiceProvider, keyed));
        Assert.Equal(expected.Config.RegionEndpoint, client.Config.RegionEndpoint);
        Assert.Equal(expected.Config.Timeout, client.Config.Timeout);
        Assert.Equal(expected.Config.MaxErrorRetry, client.Config.MaxErrorRetry);
        Assert.Equal(expected.Config.ServiceURL, client.Config.ServiceURL);
        Assert.Equal(expected.Config.AuthenticationRegion, client.Config.AuthenticationRegion);
        Assert.Equal(expected.Config.ProxyHost, client.Config.ProxyHost);
        Assert.Equal(expected.Config.UseHttp, client.Config.UseHttp);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Local_Callback_Should_See_The_Session_Route_And_Ignore_Aws_Options(bool keyed, bool tryAdd)
    {
        ServiceCollection services = Services(useLocalStack: true);
        IServiceProvider? seen = null;
        var options = new AWSOptions { Region = RegionEndpoint.USWest2 };
        Register(services, keyed, tryAdd, options, (config, provider) =>
        {
            seen = provider;
            Assert.Equal("eu-west-1", config.AuthenticationRegion);
            Assert.NotNull(config.ServiceURL);
            config.MaxErrorRetry = 5;
            ((AmazonS3Config)config).ForcePathStyle = false;
        });
        using ServiceProvider root = services.BuildServiceProvider();
        using IServiceScope scope = root.CreateScope();
        var client = Resolve(scope.ServiceProvider, keyed);
        Assert.Same(scope.ServiceProvider, seen);
        Assert.True(((AmazonS3Config)client.Config).ForcePathStyle);
        Assert.Equal(5, client.Config.MaxErrorRetry);
    }

    [Fact]
    public void Local_Callback_Should_Require_An_Opted_In_Session_At_Resolution()
    {
        ServiceCollection services = Services(useLocalStack: true);
        services.AddSingleton(Mock.Of<ISession>(MockBehavior.Strict));
        services.AddAwsService<IAmazonS3>((_, _) => throw new InvalidOperationException());
        using var provider = services.BuildServiceProvider();
        var error = Assert.Throws<LocalStackClientConfigurationException>(() => provider.GetRequiredService<IAmazonS3>());
        Assert.Contains(nameof(IConfigurableSession), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Local_Forbidden_Change_Should_Reach_The_Caller_Unwrapped()
    {
        ServiceCollection services = Services(useLocalStack: true);
        services.TryAddKeyedAwsService<IAmazonS3>("key", (config, _) => config.AuthenticationRegion = "different");
        using var provider = services.BuildServiceProvider();
        Assert.Throws<Client.Exceptions.MisconfiguredClientException>(() => provider.GetRequiredKeyedService<IAmazonS3>("key"));
    }

    [Fact]
    public void TryAdd_Should_Distinguish_Keys_And_Treat_A_Null_Key_As_Unkeyed()
    {
        ServiceCollection services = Services(useLocalStack: true);
        services.AddKeyedAwsService<IAmazonS3>("one", (config, _) => config.MaxErrorRetry = 1);
        services.TryAddKeyedAwsService<IAmazonS3>("one", (_, _) => throw new InvalidOperationException());
        services.TryAddKeyedAwsService<IAmazonS3>("two", (config, _) => config.MaxErrorRetry = 2);
        services.TryAddKeyedAwsService<IAmazonS3>(null, (config, _) => config.MaxErrorRetry = 3);
        services.TryAddAwsService<IAmazonS3>((_, _) => throw new InvalidOperationException());
        using var provider = services.BuildServiceProvider();
        var first = provider.GetRequiredKeyedService<IAmazonS3>("one");
        Assert.Same(first, provider.GetRequiredKeyedService<IAmazonS3>("one"));
        Assert.Equal(1, first.Config.MaxErrorRetry);
        Assert.Equal(2, provider.GetRequiredKeyedService<IAmazonS3>("two").Config.MaxErrorRetry);
        Assert.Equal(3, provider.GetRequiredService<IAmazonS3>().Config.MaxErrorRetry);
    }

    [Fact]
    public void Default_Options_Factory_Should_Use_The_Scope_And_TryAdd_Should_Keep_It()
    {
        ServiceCollection services = Services(useLocalStack: false);
        IServiceProvider? seen = null;
        services.AddDefaultAwsOptions(provider =>
        {
            seen = provider;
            return new AWSOptions { Region = RegionEndpoint.EUWest2, Credentials = new AnonymousAWSCredentials() };
        }, ServiceLifetime.Scoped);
        services.TryAddDefaultAwsOptions(new AWSOptions());
        services.TryAddDefaultAwsOptions(_ => throw new InvalidOperationException());
        services.AddAwsService<IAmazonS3>((c, _) => c.MaxErrorRetry = 3, ServiceLifetime.Scoped);
        using var root = services.BuildServiceProvider();
        using var scope = root.CreateScope();
        var client = scope.ServiceProvider.GetRequiredService<IAmazonS3>();
        Assert.Same(scope.ServiceProvider, seen);
        Assert.Equal(RegionEndpoint.EUWest2, client.Config.RegionEndpoint);
    }

    private static ServiceCollection Services(bool useLocalStack)
    {
        var services = new ServiceCollection();
        services.AddLocalStack(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["LocalStack:UseLocalStack"] = useLocalStack ? "true" : "false",
            ["LocalStack:Config:UseServiceUrl"] = "true",
            ["LocalStack:Session:RegionName"] = "eu-west-1",
        }).Build());
        services.AddSingleton(Mock.Of<IAwsClientFactoryWrapper>(MockBehavior.Strict));
        return services;
    }

    private static IAmazonS3 Resolve(IServiceProvider provider, bool keyed) => keyed
        ? provider.GetRequiredKeyedService<IAmazonS3>("key")
        : provider.GetRequiredService<IAmazonS3>();

    private static void Register(IServiceCollection services, bool keyed, bool tryAdd, AWSOptions options,
        Action<ClientConfig, IServiceProvider> configure)
    {
        const ServiceLifetime lifetime = ServiceLifetime.Scoped;
        IServiceCollection result = (keyed, tryAdd) switch
        {
            (true, true) => services.TryAddKeyedAwsService<IAmazonS3>("key", options, configure, lifetime),
            (true, false) => services.AddKeyedAwsService<IAmazonS3>("key", options, configure, lifetime),
            (false, true) => services.TryAddAwsService<IAmazonS3>(options, configure, lifetime),
            (false, false) => services.AddAwsService<IAmazonS3>(options, configure, lifetime),
        };
        Assert.Same(services, result);
    }
}
