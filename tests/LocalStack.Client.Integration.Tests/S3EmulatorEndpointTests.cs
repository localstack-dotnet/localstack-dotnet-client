using System.Threading.Tasks;
using Amazon.S3.Model;
using Amazon.S3.Util;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// The requests of S3 in proxy mode name the emulator. After an error the AWS SDK asks AWS for the region of a bucket only when
/// <see cref="AmazonS3Uri.IsAmazonS3Endpoint(Uri)" /> knows the host of the request.
/// </summary>
/// <remarks>Every request goes to a <see cref="RequestCapture" />, so nothing is sent.</remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class S3EmulatorEndpointTests : IDisposable
{
    private const string NewRegion = "ap-southeast-1";

    private readonly RegionTestEnvironment _environment = new();

    public void Dispose() => _environment.Dispose();

    [Theory]
    [InlineData("unchanged", "eu-central-1"), InlineData("fips and dual-stack", "eu-central-1")]
    [InlineData("SetClientRegion", NewRegion), InlineData("RegionEndpoint", NewRegion)]
    public async Task Request_Should_Name_The_Emulator_And_Sign_For_The_Region_Of_The_Client_Async(string change, string region)
    {
        using var capture = new RequestCapture();
        using var s3 = CreateClient();
        var config = (AmazonS3Config)s3.Config;
        config.UseFIPSEndpoint = config.UseDualstackEndpoint = change is "fips and dual-stack";

        switch (change)
        {
            case "SetClientRegion": new Utils.SessionReflection().SetClientRegion(s3, NewRegion); break;
            case "RegionEndpoint": config.RegionEndpoint = RegionEndpoint.GetBySystemName(NewRegion); break;
        }

        var request = await capture.CaptureAsync(() => s3.GetObjectAsync("bucket", "key", TestContext.Current.CancellationToken));

        Assert.False(AmazonS3Uri.IsAmazonS3Endpoint(new Uri(request.Url)));
        Assert.StartsWith("http://s3-emulator:4566/bucket/key", request.Url, StringComparison.Ordinal);
        Assert.Equal(region, request.ScopeRegion);
        Assert.Equal((null, region, "s3-emulator", 4566), (config.ServiceURL, config.RegionEndpoint.SystemName, config.ProxyHost, config.ProxyPort));
    }

    [Fact]
    public async Task Presigned_Url_Should_Name_The_Emulator_Async()
    {
        using var s3 = CreateClient();

        var url = await s3.GetPreSignedURLAsync(new GetPreSignedUrlRequest { BucketName = "bucket", Key = "key", Protocol = Amazon.S3.Protocol.HTTP, Expires = DateTime.UtcNow.AddMinutes(5) });

        Assert.StartsWith("http://s3-emulator:4566/bucket/key?", url, StringComparison.Ordinal);
        Assert.Contains("%2Feu-central-1%2Fs3%2F", url, StringComparison.Ordinal);
    }

    private AmazonS3Client CreateClient() => (AmazonS3Client)new Session(new SessionOptions("s3-id", "s3-secret", "s3-token", "eu-central-1"),
        new Config(new ConfigOptions("s3-emulator", useSsl: false, edgePort: 4566)), new ProfileSessionReflection(_environment.EmptyProfile())).CreateClientByInterface<IAmazonS3>();
}
