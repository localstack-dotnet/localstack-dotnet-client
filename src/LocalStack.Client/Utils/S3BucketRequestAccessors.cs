#if NET10_0_OR_GREATER
using System.Runtime.CompilerServices;

namespace LocalStack.Client.Utils;

/// <summary>
/// Reaches the <c>AWSSDK.S3</c> bucket request members through <see cref="UnsafeAccessorAttribute" />, which needs no
/// reflection and stays Native AOT safe. A member that is missing, or whose signature changed, throws a
/// <see cref="MissingMemberException" /> at the call, which each method turns into <see langword="false" />.
/// </summary>
internal sealed class S3BucketRequestAccessors : IS3BucketRequestMembers
{
    private const string PutBucketRequest = "Amazon.S3.Model.PutBucketRequest, AWSSDK.S3";
    private const string PutBucketConfiguration = "Amazon.S3.Model.PutBucketConfiguration, AWSSDK.S3";
    private const string DeleteBucketRequest = "Amazon.S3.Model.DeleteBucketRequest, AWSSDK.S3";
    private const string S3Region = "Amazon.S3.S3Region, AWSSDK.S3";
    private const string LocationInfo = "Amazon.S3.Model.LocationInfo, AWSSDK.S3";
    private const string BucketLocationConstraint = "Amazon.S3.BucketLocationConstraint, AWSSDK.S3";

    public bool TryGetPutBucket(object request, out bool useClientRegion, out string? bucketRegionName, out bool regionChosen)
    {
        try
        {
            useClientRegion = PutUseClientRegion(request);
            bucketRegionName = PutBucketRegionName(request);
            object? configuration = PutConfiguration(request);
            regionChosen = PutBucketRegion(request) is not null || !string.IsNullOrEmpty(bucketRegionName) ||
                           (configuration is not null && (ConfigurationLocation(configuration) is not null || ConfigurationLocationConstraint(configuration) is not null));
            return true;
        }
        catch (Exception exception) when (exception is MissingMemberException or TypeLoadException)
        {
            (useClientRegion, bucketRegionName, regionChosen) = (false, null, false);
            return false;
        }
    }

    public bool TrySetPutBucketRegionName(object request, string? value)
    {
        try
        {
            SetPutBucketRegionName(request, value);
            return true;
        }
        catch (Exception exception) when (exception is MissingMemberException or TypeLoadException)
        {
            return false;
        }
    }

    public bool TryGetDeleteBucket(object request, out bool useClientRegion, out bool regionChosen)
    {
        try
        {
            useClientRegion = DeleteUseClientRegion(request);
            regionChosen = DeleteBucketRegion(request) is not null;
            return true;
        }
        catch (Exception exception) when (exception is MissingMemberException or TypeLoadException)
        {
            (useClientRegion, regionChosen) = (false, false);
            return false;
        }
    }

    public bool TrySetDeleteBucketUseClientRegion(object request, bool value)
    {
        try
        {
            SetDeleteUseClientRegion(request, value);
            return true;
        }
        catch (Exception exception) when (exception is MissingMemberException or TypeLoadException)
        {
            return false;
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_UseClientRegion")]
    private static extern bool PutUseClientRegion([UnsafeAccessorType(PutBucketRequest)] object request);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_BucketRegion")]
    [return: UnsafeAccessorType(S3Region)]
    private static extern object? PutBucketRegion([UnsafeAccessorType(PutBucketRequest)] object request);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_BucketRegionName")]
    private static extern string? PutBucketRegionName([UnsafeAccessorType(PutBucketRequest)] object request);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_BucketRegionName")]
    private static extern void SetPutBucketRegionName([UnsafeAccessorType(PutBucketRequest)] object request, string? value);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_PutBucketConfiguration")]
    [return: UnsafeAccessorType(PutBucketConfiguration)]
    private static extern object? PutConfiguration([UnsafeAccessorType(PutBucketRequest)] object request);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Location")]
    [return: UnsafeAccessorType(LocationInfo)]
    private static extern object? ConfigurationLocation([UnsafeAccessorType(PutBucketConfiguration)] object configuration);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_LocationConstraint")]
    [return: UnsafeAccessorType(BucketLocationConstraint)]
    private static extern object? ConfigurationLocationConstraint([UnsafeAccessorType(PutBucketConfiguration)] object configuration);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_UseClientRegion")]
    private static extern bool DeleteUseClientRegion([UnsafeAccessorType(DeleteBucketRequest)] object request);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_UseClientRegion")]
    private static extern void SetDeleteUseClientRegion([UnsafeAccessorType(DeleteBucketRequest)] object request, bool value);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_BucketRegion")]
    [return: UnsafeAccessorType(S3Region)]
    private static extern object? DeleteBucketRegion([UnsafeAccessorType(DeleteBucketRequest)] object request);
}
#endif
