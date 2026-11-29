namespace LocalStack.Client.Functional.Tests.Scenarios.S3;

public abstract class BaseS3Scenario : BaseScenario
{
    protected const string BucketName = "test-bucket-3";
    private const string FilePath = "SampleData.txt";
    protected const string Key = "SampleData.txt";

    protected BaseS3Scenario(IEmulatorFixture localStackFixture, string configFile = TestConstants.LocalStackConfig,
                             bool useServiceUrl = false) : base(localStackFixture, configFile, useServiceUrl)
    {
        AmazonS3 = GetScenarioClient<IAmazonS3>();
    }

    protected IAmazonS3 AmazonS3 { get; private set; }

    [Fact]
    public async Task S3Service_Should_Create_A_Bucket_Async()
    {
        var bucketName = Guid.NewGuid().ToString();
        PutBucketResponse putBucketResponse = await CreateTestBucketAsync(bucketName, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, putBucketResponse.HttpStatusCode);
    }

    [Fact]
    public async Task S3Service_Should_Delete_A_Bucket_Async()
    {
        var bucketName = Guid.NewGuid().ToString();
        PutBucketResponse putBucketResponse = await CreateTestBucketAsync(bucketName, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, putBucketResponse.HttpStatusCode);

        DeleteBucketResponse deleteBucketResponse = await DeleteTestBucketAsync(bucketName, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NoContent, deleteBucketResponse.HttpStatusCode);
    }

    [Fact]
    public async Task S3Service_Should_Upload_A_File_To_A_Bucket_Async()
    {
        var bucketName = Guid.NewGuid().ToString();
        await CreateTestBucketAsync(bucketName, TestContext.Current.CancellationToken);
        await UploadTestFileAsync(key: Key, bucketName: bucketName, cancellationToken: TestContext.Current.CancellationToken);

        GetObjectResponse getObjectResponse = await AmazonS3.GetObjectAsync(bucketName, Key, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, getObjectResponse.HttpStatusCode);
    }

    [Fact]
    public async Task S3Service_Should_Delete_A_File_To_A_Bucket_Async()
    {
        var bucketName = Guid.NewGuid().ToString();
        await CreateTestBucketAsync(bucketName, TestContext.Current.CancellationToken);
        await UploadTestFileAsync(key: Key, bucketName: bucketName, cancellationToken: TestContext.Current.CancellationToken);

        DeleteObjectResponse deleteObjectResponse = await AmazonS3.DeleteObjectAsync(bucketName, Key, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, deleteObjectResponse.HttpStatusCode);
    }

    [Fact]
    public async Task S3Service_Should_List_Files_In_A_Bucket_Async()
    {
        var bucketName = Guid.NewGuid().ToString();
        await CreateTestBucketAsync(bucketName, TestContext.Current.CancellationToken);

        const int uploadCount = 4;
        var fileNames = new string[uploadCount];

        for (var i = 0; i < uploadCount; i++)
        {
            var fileName = $"SampleData{i}.txt";

            await UploadTestFileAsync(fileName, bucketName, TestContext.Current.CancellationToken);
            fileNames[i] = fileName;
        }

        ListObjectsResponse listObjectsResponse = await AmazonS3.ListObjectsAsync(bucketName, TestContext.Current.CancellationToken);
        List<S3Object> s3Objects = listObjectsResponse.S3Objects;

        Assert.Equal(uploadCount, s3Objects.Count);
        Assert.All(fileNames, s => Assert.NotNull(s3Objects.Find(o => string.Equals(o.Key, s, StringComparison.Ordinal))));
    }

    protected async Task<PutBucketResponse> CreateTestBucketAsync(string? bucketName = null, CancellationToken cancellationToken = default)
    {
        string effectiveBucketName = bucketName ?? BucketName;
        var putBucketRequest = new PutBucketRequest { BucketName = effectiveBucketName, UseClientRegion = true };

        PutBucketResponse putBucketResponse = await AmazonS3.PutBucketAsync(putBucketRequest, cancellationToken).ConfigureAwait(false);

        // S3 refuses to drop a non-empty bucket, and these scenarios upload into it, so the objects go first.
        // Teardown runs after a cancelled test too, so it does not take the test's token.
        TrackForCleanup(effectiveBucketName, () => AmazonS3Util.DeleteS3BucketWithObjectsAsync(AmazonS3, effectiveBucketName, CancellationToken.None));

        return putBucketResponse;
    }

    protected async Task<DeleteBucketResponse> DeleteTestBucketAsync(string? bucketName = null, CancellationToken cancellationToken = default)
    {
        string effectiveBucketName = bucketName ?? BucketName;
        var deleteBucketRequest = new DeleteBucketRequest { BucketName = effectiveBucketName, UseClientRegion = true };

        DeleteBucketResponse deleteBucketResponse = await AmazonS3.DeleteBucketAsync(deleteBucketRequest, cancellationToken).ConfigureAwait(false);

        UntrackCleanup(effectiveBucketName);

        return deleteBucketResponse;
    }

    protected async Task UploadTestFileAsync(string? key = null, string? bucketName = null, CancellationToken cancellationToken = default)
    {
        using var fileTransferUtility = new TransferUtility(AmazonS3);

        await fileTransferUtility.UploadAsync(FilePath, bucketName ?? BucketName, key ?? Key, cancellationToken).ConfigureAwait(false);
    }
}
