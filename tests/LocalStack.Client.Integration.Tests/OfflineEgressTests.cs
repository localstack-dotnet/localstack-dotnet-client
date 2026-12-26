using System.Threading.Tasks;
using LocalStack.Tests.Common;

namespace LocalStack.Client.Integration.Tests;

public sealed class OfflineEgressTests
{
    [Fact]
    public async Task Offline_Test_Should_Not_Send_A_Request_To_Another_Host_Async()
    {
        // The name never resolves, so nothing leaves the machine even without the guard.
        using var client = new AmazonS3Client(new BasicAWSCredentials("offline-id", "offline-secret"), new AmazonS3Config { ServiceURL = "http://aws.invalid", MaxErrorRetry = 0 });

        await Assert.ThrowsAsync<EgressBlockedException>(() => client.ListBucketsAsync(TestContext.Current.CancellationToken));
    }
}
