using System.Threading.Tasks;
using Amazon.S3.Model;
using LocalStack.Client.Integration.Tests.SdkContract;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// Proves that <see cref="RegionTestEnvironment" /> keeps the developer's region out of a case. The SDK's region fallback reads
/// the default profile through paths it caches once per process, so the scope selects its own files through
/// <see cref="AWSConfigs.AWSProfilesLocation" />; it also skips the process-wide <see cref="AWSConfigs.AWSRegion" /> and the
/// Windows .NET SDK credential store. A region the user's own profile set made the plain-SDK S3 expectations fail on a
/// developer machine.
/// </summary>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class RegionTestEnvironmentTests
{
    [Fact]
    public void Scope_Should_Select_Its_Own_Profile_Files_Without_The_Cached_Variables()
    {
        string? before = AWSConfigs.AWSProfilesLocation;
        using (new RegionTestEnvironment())
        {
            // A set AWS_CONFIG_FILE would make the SDK read the path it cached at its first profile access.
            Assert.Null(Environment.GetEnvironmentVariable("AWS_CONFIG_FILE"));
            Assert.Null(Environment.GetEnvironmentVariable("AWS_SHARED_CREDENTIALS_FILE"));
            Assert.StartsWith(System.IO.Path.GetTempPath(), AWSConfigs.AWSProfilesLocation, StringComparison.Ordinal);
        }

        Assert.Equal(before, AWSConfigs.AWSProfilesLocation);
    }

    [Fact]
    public void Scope_Should_Skip_The_Sdk_Credential_Store_And_Restore_The_Setting()
    {
        bool before = AWSConfigs.DisableLegacyPersistenceStore;
        using (new RegionTestEnvironment())
        {
            Assert.True(AWSConfigs.DisableLegacyPersistenceStore);
        }

        Assert.Equal(before, AWSConfigs.DisableLegacyPersistenceStore);
    }

    [Fact]
    public async Task Scope_Should_Keep_A_Process_Wide_Region_Out_Of_The_Plain_Sdk_Async()
    {
        string? before = AWSConfigs.AWSRegion;
        AWSConfigs.AWSRegion = "eu-west-2";
        try
        {
            using (var environment = new RegionTestEnvironment())
            {
                using var capture = new RequestCapture();
                using var plain = new AmazonS3Client(new BasicAWSCredentials("scope-id", "scope-secret"), new AmazonS3Config
                {
                    ServiceURL = "http://scope-emulator:4566",
                    AuthenticationRegion = "eu-central-1",
                    ForcePathStyle = true,
                    Profile = environment.EmptyProfile(),
                });

                CapturedRequest put = await capture.CaptureAsync(() => plain.PutBucketAsync(new PutBucketRequest { BucketName = "scope-bucket" },
                    TestContext.Current.CancellationToken));

                Assert.Empty(put.LocationConstraints);
            }

            Assert.Equal("eu-west-2", AWSConfigs.AWSRegion);
        }
        finally
        {
            AWSConfigs.AWSRegion = before;
        }
    }
}
