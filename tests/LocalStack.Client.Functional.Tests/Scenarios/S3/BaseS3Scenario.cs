namespace LocalStack.Client.Functional.Tests.Scenarios.S3;

public abstract class BaseS3Scenario : BaseScenario
{
    private const string FilePath = "SampleData.txt";
    private const string Key = "SampleData.txt";

    protected BaseS3Scenario(IEmulatorFixture localStackFixture, string configFile = TestConstants.LocalStackConfig,
                             bool useServiceUrl = false) : base(localStackFixture, configFile, useServiceUrl)
    {
        AmazonS3 = GetScenarioClient<IAmazonS3>();
    }

    protected IAmazonS3 AmazonS3 { get; private set; }

    [Fact]
    public async Task S3Service_Should_Upload_A_File_And_Delete_The_Bucket_Async()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var bucketName = Guid.NewGuid().ToString();
        await CreateTestBucketAsync(bucketName, cancellationToken);
        await UploadTestFileAsync(bucketName, cancellationToken);

        using GetObjectResponse getObjectResponse = await AmazonS3.GetObjectAsync(bucketName, Key, cancellationToken);
        using var reader = new StreamReader(getObjectResponse.ResponseStream);
        Assert.Equal(await File.ReadAllTextAsync(FilePath, cancellationToken), await reader.ReadToEndAsync(cancellationToken));

        await AmazonS3.DeleteObjectAsync(bucketName, Key, cancellationToken);
        DeleteBucketResponse deleteBucketResponse = await AmazonS3.DeleteBucketAsync(new DeleteBucketRequest { BucketName = bucketName, UseClientRegion = true }, cancellationToken);
        UntrackCleanup(bucketName);
        Assert.Equal(HttpStatusCode.NoContent, deleteBucketResponse.HttpStatusCode);
    }

    private async Task CreateTestBucketAsync(string bucketName, CancellationToken cancellationToken)
    {
        await AmazonS3.PutBucketAsync(new PutBucketRequest { BucketName = bucketName, UseClientRegion = true }, cancellationToken).ConfigureAwait(false);

        // S3 refuses to drop a non-empty bucket, and these scenarios upload into it, so the objects go first.
        // Teardown runs after a cancelled test too, so it does not take the test's token.
        TrackForCleanup(bucketName, () => AmazonS3Util.DeleteS3BucketWithObjectsAsync(AmazonS3, bucketName, CancellationToken.None));
    }

    private async Task UploadTestFileAsync(string bucketName, CancellationToken cancellationToken)
    {
        using var fileTransferUtility = new TransferUtility(AmazonS3);

        await fileTransferUtility.UploadAsync(FilePath, bucketName, Key, cancellationToken).ConfigureAwait(false);
    }
}
