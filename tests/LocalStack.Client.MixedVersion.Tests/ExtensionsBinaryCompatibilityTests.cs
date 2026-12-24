using System;
using System.Collections.Generic;
using System.IO;
using Amazon;
using Amazon.Extensions.NETCore.Setup;
using Amazon.Runtime;
using Amazon.Runtime.Internal;
using Amazon.S3;
using LocalStack.Client.Contracts;
using LocalStack.Client.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace LocalStack.Client.MixedVersion.Tests;

public sealed class ExtensionsBinaryCompatibilityTests : IDisposable
{
    private const string LocalStackHost = "127.0.0.1";
    private const int EdgePort = 4516;
    private const string LocalStackRegion = "eu-central-1";
    private readonly DirectoryInfo _profiles = Directory.CreateTempSubdirectory("localstack-mixed-version-");

    public ExtensionsBinaryCompatibilityTests()
    {
        // This dedicated test process never reads or restores the caller's environment values.
        string credentials = Path.Combine(_profiles.FullName, "credentials");
        string config = Path.Combine(_profiles.FullName, "config");
        File.WriteAllText(credentials, string.Empty);
        File.WriteAllText(config, string.Empty);
        Environment.SetEnvironmentVariable("AWS_CONFIG_FILE", config);
        Environment.SetEnvironmentVariable("AWS_SHARED_CREDENTIALS_FILE", credentials);
        Environment.SetEnvironmentVariable("AWS_EC2_METADATA_DISABLED", "true");
        Environment.SetEnvironmentVariable("AWS_IGNORE_CONFIGURED_ENDPOINT_URLS", "true");
        AWSConfigs.AWSProfilesLocation = credentials;
        AWSConfigs.DisableLegacyPersistenceStore = true;
        FallbackInternalConfigurationFactory.Reset();
    }

    public void Dispose() => _profiles.Delete(recursive: true);

    [Fact]
    public void Published_Registration_Default_Should_Resolve_Through_The_LocalStack_Proxy()
    {
        ServiceCollection services = CreateServices(useLocalStack: true);
        services.AddAwsService<IAmazonS3>();
        using ServiceProvider provider = services.BuildServiceProvider();

        AssertProxyConfiguration(provider.GetRequiredService<IAmazonS3>().Config);

        // Warnings are errors: this direct ISession call must not bind to the obsolete overload.
        ISession session = provider.GetRequiredService<ISession>();
        using AmazonServiceClient parameterless = session.CreateClientByInterface<IAmazonS3>();
        AssertProxyConfiguration(parameterless.Config);
    }

    [Fact]
    public void Published_Registration_With_True_Should_Resolve_With_A_LocalStack_ServiceUrl_And_No_Proxy()
    {
        ServiceCollection services = CreateServices(useLocalStack: true);
        services.AddAwsService<IAmazonS3>(useServiceUrl: true);
        using ServiceProvider provider = services.BuildServiceProvider();

        IClientConfig config = provider.GetRequiredService<IAmazonS3>().Config;
        Assert.Equal("http://127.0.0.1:4516/", config.ServiceURL);
        Assert.True(string.IsNullOrEmpty(config.ProxyHost));
        Assert.Equal(0, config.ProxyPort);
        Assert.Null(config.RegionEndpoint);
        Assert.Equal(LocalStackRegion, config.AuthenticationRegion);
    }

    [Fact]
    public void Published_Registration_With_True_Should_Accept_A_Blank_RegionName_With_The_Setting_Off()
    {
        ServiceCollection services = CreateServices(useLocalStack: true, regionName: string.Empty);
        services.AddAwsService<IAmazonS3>(useServiceUrl: true);
        using ServiceProvider provider = services.BuildServiceProvider();

        IClientConfig config = provider.GetRequiredService<IAmazonS3>().Config;
        Assert.Equal("http://127.0.0.1:4516/", config.ServiceURL);
        Assert.True(string.IsNullOrEmpty(config.ProxyHost));
        Assert.Equal(0, config.ProxyPort);
        Assert.Null(config.RegionEndpoint);
        Assert.Null(config.AuthenticationRegion);
    }

    [Fact]
    public void Published_Registration_In_Aws_Mode_Should_Use_The_Aws_Factory_Options()
    {
        ServiceCollection services = CreateServices(useLocalStack: false);
        services.AddAwsService<IAmazonS3>(new AWSOptions
        {
            Credentials = new BasicAWSCredentials("fixture-id", "fixture-secret"),
            Region = RegionEndpoint.APSoutheast2,
        });
        using ServiceProvider provider = services.BuildServiceProvider();

        IClientConfig config = provider.GetRequiredService<IAmazonS3>().Config;
        Assert.Equal("ap-southeast-2", config.RegionEndpoint.SystemName);
        Assert.Null(config.ServiceURL);
        Assert.True(string.IsNullOrEmpty(config.ProxyHost));
        Assert.Equal(0, config.ProxyPort);
        Assert.Null(config.AuthenticationRegion);
    }

    private static ServiceCollection CreateServices(bool useLocalStack, string regionName = LocalStackRegion)
    {
        var settings = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["LocalStack:UseLocalStack"] = useLocalStack ? "true" : "false",
            ["LocalStack:Session:AwsAccessKeyId"] = "fixture-id",
            ["LocalStack:Session:AwsAccessKey"] = "fixture-secret",
            ["LocalStack:Session:AwsSessionToken"] = "fixture-token",
            ["LocalStack:Session:RegionName"] = regionName,
            ["LocalStack:Config:LocalStackHost"] = LocalStackHost,
            ["LocalStack:Config:EdgePort"] = "4516",
        };
        var services = new ServiceCollection();
        services.AddLocalStack(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        return services;
    }

    private static void AssertProxyConfiguration(IClientConfig config)
    {
        Assert.Null(config.ServiceURL);
        Assert.Equal(LocalStackHost, config.ProxyHost);
        Assert.Equal(EdgePort, config.ProxyPort);
        Assert.Equal(LocalStackRegion, config.RegionEndpoint.SystemName);
        Assert.Null(config.AuthenticationRegion);
    }
}
