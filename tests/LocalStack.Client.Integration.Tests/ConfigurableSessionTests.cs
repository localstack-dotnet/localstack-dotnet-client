using System.Linq;

namespace LocalStack.Client.Integration.Tests;

public sealed class ConfigurableSessionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Callback_Should_Keep_User_Settings_And_Reapply_Path_Style(bool byInterface)
    {
        IConfigurableSession session = Assert.IsAssignableFrom<IConfigurableSession>(SessionStandalone.Init().Create());
        static void Configure(ClientConfig config)
        {
            var s3 = Assert.IsType<AmazonS3Config>(config);
            Assert.True(s3.ForcePathStyle);
            s3.ForcePathStyle = false;
            s3.UseArnRegion = true;
            s3.Timeout = TimeSpan.FromSeconds(23);
        }

        using AmazonServiceClient client = byInterface
            ? session.CreateClientByInterface<IAmazonS3>(Configure)
            : session.CreateClientByImplementation<AmazonS3Client>(Configure);
        var actual = Assert.IsType<AmazonS3Config>(client.Config);
        Assert.True(actual.ForcePathStyle);
        Assert.True(actual.UseArnRegion);
        Assert.Equal(TimeSpan.FromSeconds(23), actual.Timeout);
    }

    [Fact]
    public void S3_Accelerate_Should_Fail_At_Construction()
    {
        var session = Assert.IsAssignableFrom<IConfigurableSession>(SessionStandalone.Init().Create());
        var failure = Assert.Throws<TargetInvocationException>(() => session.CreateClientByInterface<IAmazonS3>(config =>
        {
            var s3 = (AmazonS3Config)config;
            s3.ForcePathStyle = false;
            s3.UseAccelerateEndpoint = true;
        }));
        Assert.Contains("accelerate", failure.InnerException!.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void S3_Configuration_Setters_Should_All_Be_Classified()
    {
        // Session owns path style, which also excludes accelerate. Remaining S3 settings are user-owned.
        string[] classified = ["ForcePathStyle", "UseAccelerateEndpoint", "UseArnRegion", "DisableMultiregionAccessPoints",
            "USEast1RegionalEndpointValue", "DisableS3ExpressSessionAuth", "S3ExpressCredentialProvider"];
        var setters = typeof(AmazonS3Config).GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(property => property.SetMethod is { IsPublic: true }).Select(property => property.Name);
        Assert.Equal(classified.OrderBy(x => x, StringComparer.Ordinal), setters.OrderBy(x => x, StringComparer.Ordinal));
    }
}
