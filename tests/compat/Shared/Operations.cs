using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Amazon.DynamoDBv2;
using Amazon.DynamoDBv2.Model;
using Amazon.IoTJobsDataPlane;
using Amazon.IoTJobsDataPlane.Model;
using Amazon.IotData;
using Amazon.IotData.Model;
using Amazon.Lambda;
using Amazon.Lambda.Model;
using Amazon.MediaStoreData;
using Amazon.MediaStoreData.Model;
using Amazon.RDS;
using Amazon.RDS.Model;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.SimpleNotificationService;
using Amazon.SimpleNotificationService.Model;
using Amazon.SQS;
using Amazon.SQS.Model;
using S3PutObjectRequest = Amazon.S3.Model.PutObjectRequest;

namespace LocalStack.Client.Compat.Harness;

/// <summary>The operations whose request the harness captures, chosen per service and scenario action.</summary>
/// <remarks>Each call ends in the request capture, before the HTTP handler, so nothing is sent.</remarks>
internal static class Operations
{
    public static async Task CaptureAsync(IDictionary<string, string> observations, AmazonServiceClient client, string action, CancellationToken cancellationToken)
    {
        try
        {
            await SendAsync(client, action, cancellationToken).ConfigureAwait(false);
            observations["request.outcome"] = "sent: the capture handler did not run";
        }
        catch (RequestCapturedException captured)
        {
            observations["request.outcome"] = "captured";
            foreach (KeyValuePair<string, string> observation in captured.Observations)
            {
                observations[observation.Key] = observation.Value;
            }
        }
        catch (Exception exception)
        {
            observations["request.outcome"] = Observation.Describe(exception);
        }
    }

    private static Task SendAsync(AmazonServiceClient client, string action, CancellationToken cancellationToken) => (client, action) switch
    {
        (IAmazonS3 s3, ScenarioActions.PutBucket) => s3.PutBucketAsync(new PutBucketRequest { BucketName = "compat-bucket" }, cancellationToken),
        (IAmazonS3 s3, ScenarioActions.DeleteBucket) => s3.DeleteBucketAsync(new DeleteBucketRequest { BucketName = "compat-bucket" }, cancellationToken),
        (IAmazonS3 s3, ScenarioActions.PutObject) => s3.PutObjectAsync(new S3PutObjectRequest { BucketName = "compat-bucket", Key = "compat-key", ContentBody = "compat" }, cancellationToken),
        (IAmazonS3 s3, _) => s3.ListBucketsAsync(new ListBucketsRequest(), cancellationToken),
        (IAmazonSimpleNotificationService sns, _) => sns.ListTopicsAsync(new ListTopicsRequest(), cancellationToken),
        (IAmazonSQS sqs, _) => sqs.ListQueuesAsync(new ListQueuesRequest(), cancellationToken),
        (IAmazonDynamoDB dynamoDb, _) => dynamoDb.ListTablesAsync(new ListTablesRequest(), cancellationToken),
        (IAmazonLambda lambda, _) => lambda.ListFunctionsAsync(new ListFunctionsRequest(), cancellationToken),
        (IAmazonIotData iotData, _) => iotData.ListRetainedMessagesAsync(new ListRetainedMessagesRequest(), cancellationToken),
        (IAmazonIoTJobsDataPlane jobs, _) => jobs.GetPendingJobExecutionsAsync(new GetPendingJobExecutionsRequest { ThingName = "compat-thing" }, cancellationToken),
        (IAmazonMediaStoreData mediaStore, _) => mediaStore.ListItemsAsync(new ListItemsRequest(), cancellationToken),
        // A cross-region copy: SourceRegion set and no PreSignedUrl, so the SDK presigns for the source region (B29).
        (IAmazonRDS rds, _) => rds.CopyDBSnapshotAsync(new CopyDBSnapshotRequest
        {
            SourceDBSnapshotIdentifier = "arn:aws:rds:us-west-2:000000000000:snapshot:compat-snapshot",
            TargetDBSnapshotIdentifier = "compat-snapshot-copy",
            SourceRegion = "us-west-2",
        }, cancellationToken),
        _ => throw new NotSupportedException($"No captured operation for {client.Config.ServiceId}."),
    };
}
