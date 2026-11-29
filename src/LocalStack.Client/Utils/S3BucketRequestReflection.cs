#if !NET10_0_OR_GREATER
using System.Collections.Concurrent;

namespace LocalStack.Client.Utils;

/// <summary>
/// Reaches the <c>AWSSDK.S3</c> bucket request members through reflection on the <c>netstandard2.0</c> and <c>net472</c>
/// assets, which are not trimmed. A property is used only when it exists with the expected type and accessors; otherwise each
/// method returns <see langword="false" />.
/// </summary>
internal sealed class S3BucketRequestReflection : IS3BucketRequestMembers
{
    private readonly ConcurrentDictionary<(Type Type, string Name), PropertyInfo?> _properties = new();

    public bool TryGetPutBucket(object request, out bool useClientRegion, out string? bucketRegionName, out bool regionChosen)
    {
        (useClientRegion, bucketRegionName, regionChosen) = (false, null, false);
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

        useClientRegion = (bool)use.GetValue(request)!;
        bucketRegionName = (string?)regionName.GetValue(request);
        regionChosen = region.GetValue(request) is not null || !string.IsNullOrEmpty(bucketRegionName) || configured;
        return true;
    }

    public bool TrySetPutBucketRegionName(object request, string? value)
    {
        PropertyInfo? regionName = Find(request.GetType(), "BucketRegionName", "System.String", write: true);
        regionName?.SetValue(request, value);
        return regionName is not null;
    }

    public bool TryGetDeleteBucket(object request, out bool useClientRegion, out bool regionChosen)
    {
        (useClientRegion, regionChosen) = (false, false);
        PropertyInfo? use = Find(request.GetType(), "UseClientRegion", "System.Boolean", write: true);
        PropertyInfo? region = Find(request.GetType(), "BucketRegion", "Amazon.S3.S3Region", write: false);
        if (use is null || region is null)
        {
            return false;
        }

        useClientRegion = (bool)use.GetValue(request)!;
        regionChosen = region.GetValue(request) is not null;
        return true;
    }

    public bool TrySetDeleteBucketUseClientRegion(object request, bool value)
    {
        PropertyInfo? use = Find(request.GetType(), "UseClientRegion", "System.Boolean", write: true);
        use?.SetValue(request, value);
        return use is not null;
    }

    // One lookup per declaring type and property; a missing property, another type or a missing accessor counts as not found.
    private PropertyInfo? Find(Type type, string name, string propertyType, bool write) =>
        _properties.GetOrAdd((type, name), key => Lookup(key.Type, key.Name, propertyType, write));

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
