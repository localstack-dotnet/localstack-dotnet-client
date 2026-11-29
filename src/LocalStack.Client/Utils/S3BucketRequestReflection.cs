#if !NET10_0_OR_GREATER
using System.Collections.Concurrent;

namespace LocalStack.Client.Utils;

/// <summary>
/// Reaches the <c>AWSSDK.S3</c> bucket request members through reflection on the <c>netstandard2.0</c> and <c>net472</c>
/// assets, which are not trimmed. A property is used only when it exists with the expected type and accessors, and a lookup or
/// accessor that throws counts as missing; either way each method returns <see langword="false" /> instead of throwing.
/// </summary>
internal sealed class S3BucketRequestReflection : IS3BucketRequestMembers
{
    private readonly ConcurrentDictionary<(Type Type, string Name, string PropertyType, bool Write), PropertyInfo?> _properties = new();

    public bool TryGetPutBucket(object request, out bool useClientRegion, out string? bucketRegionName, out bool regionChosen)
    {
        (useClientRegion, bucketRegionName, regionChosen) = (false, null, false);
        try
        {
            Type type = request.GetType();
            PropertyInfo? use = Find(type, "UseClientRegion", "System.Boolean", write: false);
            PropertyInfo? region = Find(type, "BucketRegion", "Amazon.S3.S3Region", write: false);
            PropertyInfo? regionName = Find(type, "BucketRegionName", "System.String", write: true);
            PropertyInfo? configurationProperty = Find(type, "PutBucketConfiguration", "Amazon.S3.Model.PutBucketConfiguration", write: false);
            if (use is null || region is null || regionName is null || configurationProperty is null)
            {
                return false;
            }

            object? configuration = configurationProperty.GetValue(request);
            bool configured = false;
            if (configuration is not null)
            {
                PropertyInfo? location = Find(configuration.GetType(), "Location", "Amazon.S3.Model.LocationInfo", write: false);
                PropertyInfo? constraint = Find(configuration.GetType(), "LocationConstraint", "Amazon.S3.BucketLocationConstraint", write: false);
                if (location is null || constraint is null)
                {
                    return false;
                }

                configured = location.GetValue(configuration) is not null || constraint.GetValue(configuration) is not null;
            }

            bool useClientRegionValue = (bool)use.GetValue(request)!;
            string? regionNameValue = (string?)regionName.GetValue(request);
            bool chosen = region.GetValue(request) is not null || !string.IsNullOrEmpty(regionNameValue) || configured;
            (useClientRegion, bucketRegionName, regionChosen) = (useClientRegionValue, regionNameValue, chosen);
            return true;
        }
        catch (Exception exception) when (IsReflectionFailure(exception))
        {
            return false;
        }
    }

    public bool TrySetPutBucketRegionName(object request, string? value) => TrySet(request, "BucketRegionName", "System.String", value);

    public bool TryGetDeleteBucket(object request, out bool useClientRegion, out bool regionChosen)
    {
        (useClientRegion, regionChosen) = (false, false);
        try
        {
            PropertyInfo? use = Find(request.GetType(), "UseClientRegion", "System.Boolean", write: true);
            PropertyInfo? region = Find(request.GetType(), "BucketRegion", "Amazon.S3.S3Region", write: false);
            if (use is null || region is null)
            {
                return false;
            }

            bool useValue = (bool)use.GetValue(request)!;
            bool chosen = region.GetValue(request) is not null;
            (useClientRegion, regionChosen) = (useValue, chosen);
            return true;
        }
        catch (Exception exception) when (IsReflectionFailure(exception))
        {
            return false;
        }
    }

    public bool TrySetDeleteBucketUseClientRegion(object request, bool value) => TrySet(request, "UseClientRegion", "System.Boolean", value);

    // A member that is ambiguous, inaccessible, of another shape, or whose accessor throws counts as not found, as on net10+.
    private static bool IsReflectionFailure(Exception exception) =>
        exception is AmbiguousMatchException or TargetInvocationException or TargetException or ArgumentException or InvalidCastException or MemberAccessException;

    private bool TrySet(object request, string name, string propertyType, object? value)
    {
        try
        {
            PropertyInfo? property = Find(request.GetType(), name, propertyType, write: true);
            property?.SetValue(request, value);
            return property is not null;
        }
        catch (Exception exception) when (IsReflectionFailure(exception))
        {
            return false;
        }
    }

    // One lookup per declaring type, property, expected type and accessor need; a missing property, another type or a missing
    // accessor counts as not found.
    private PropertyInfo? Find(Type type, string name, string propertyType, bool write) =>
        _properties.GetOrAdd((type, name, propertyType, write), key => Lookup(key.Type, key.Name, key.PropertyType, key.Write));

    private static PropertyInfo? Lookup(Type type, string name, string propertyType, bool write)
    {
        PropertyInfo? property = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
        return property is not null && string.Equals(property.PropertyType.FullName, propertyType, StringComparison.Ordinal) && property.CanRead &&
               (!write || property.CanWrite)
            ? property
            : null;
    }
}
#endif
