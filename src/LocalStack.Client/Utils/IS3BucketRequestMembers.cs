namespace LocalStack.Client.Utils;

/// <summary>
/// The <c>AWSSDK.S3</c> request members <see cref="S3BucketRegion" /> reads and writes, reached without a reference to that
/// package. Every method returns <see langword="false" /> instead of throwing when the member is missing or its signature
/// changed, so the handler can fall back to the AWS SDK's own behavior.
/// </summary>
internal interface IS3BucketRequestMembers
{
    /// <summary>
    /// Reads <c>PutBucketRequest.UseClientRegion</c> and <c>BucketRegionName</c>, and whether the request already chose a
    /// region through <c>BucketRegion</c>, <c>BucketRegionName</c>, or <c>PutBucketConfiguration.Location</c> or <c>LocationConstraint</c>.
    /// </summary>
    public bool TryGetPutBucket(object request, out bool useClientRegion, out string? bucketRegionName, out bool regionChosen);

    /// <summary>Writes <c>PutBucketRequest.BucketRegionName</c>.</summary>
    public bool TrySetPutBucketRegionName(object request, string? value);

    /// <summary>Reads <c>DeleteBucketRequest.UseClientRegion</c>, and whether the request already chose a region through <c>BucketRegion</c>.</summary>
    public bool TryGetDeleteBucket(object request, out bool useClientRegion, out bool regionChosen);

    /// <summary>Writes <c>DeleteBucketRequest.UseClientRegion</c>.</summary>
    public bool TrySetDeleteBucketUseClientRegion(object request, bool value);
}
