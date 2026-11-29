using System.Globalization;
using Amazon.Kinesis;
using Amazon.Runtime.Internal.Util;

namespace LocalStack.Client.Integration.Tests.SdkContract;

/// <summary>
/// Pins a known AWS SDK for .NET bug: <c>TransformServiceId</c> derives the service-specific variable name with
/// <see cref="string.ToUpper()" /> and the profile <c>services</c> key with <see cref="string.ToLower()" />, both in the current
/// culture. Under a Turkish culture an <c>i</c> or <c>I</c> in a ServiceId turns into a dotted or dotless letter, so the SDK
/// looks for a name nobody sets and misses that service-specific endpoint setting.
/// </summary>
/// <remarks>
/// These assertions pin what the SDK does today, not what it should do. They fail when the SDK switches to invariant
/// casing; then delete this class and the README "Known issues" entry and the ADR 0005 note that point at it.
/// Upstream issue: upstream-issue-link (placeholder until the AWS SDK for .NET issue exists).
/// The isolation is the same as in <see cref="AwsStandardEndpointContractTests" />.
/// </remarks>
[Collection(nameof(ProcessEnvironmentCollectionDefinition))]
public sealed class AwsSdkTurkishCultureContractTests : IDisposable
{
    private const string Endpoint = "http://service-host:4566";

    private static readonly CultureInfo Turkish = new("tr-TR");

    private static readonly string[] TouchedVariables =
    [
        "AWS_ENDPOINT_URL", "AWS_IGNORE_CONFIGURED_ENDPOINT_URLS", "AWS_PROFILE", "AWS_CONFIG_FILE", "AWS_ENDPOINT_URL_S3",
        "AWS_ENDPOINT_URL_IOT_DATA_PLANE", "AWS_ENDPOINT_URL_KINESIS", "AWS_ENDPOINT_URL_CLOUDFORMATION",
    ];

    private readonly TemporaryProfiles _profiles = new();
    private readonly ProcessEnvironmentScope _environment = new(TouchedVariables);

    public void Dispose()
    {
        _environment.Dispose();
        _profiles.Dispose();
    }

    // ServiceId, the name the SDK should use, the name it derives under tr-TR (İ is dotted capital I, ı dotless small i).
    public static TheoryData<string, string, string> VariableNames => new()
    {
        { "S3", "AWS_ENDPOINT_URL_S3", "AWS_ENDPOINT_URL_S3" },
        { "IoT Data Plane", "AWS_ENDPOINT_URL_IOT_DATA_PLANE", "AWS_ENDPOINT_URL_IOT_DATA_PLANE" },
        { "Kinesis", "AWS_ENDPOINT_URL_KINESIS", "AWS_ENDPOINT_URL_KİNESİS" },
        { "CloudFormation", "AWS_ENDPOINT_URL_CLOUDFORMATION", "AWS_ENDPOINT_URL_CLOUDFORMATİON" },
    };

    public static TheoryData<string, string, string> ProfileKeys => new()
    {
        { "S3", "s3", "s3" },
        { "IoT Data Plane", "iot_data_plane", "ıot_data_plane" },
        { "Kinesis", "kinesis", "kinesis" },
        { "CloudFormation", "cloudformation", "cloudformation" },
    };

    [Theory, MemberData(nameof(VariableNames))]
    public void Turkish_Culture_Should_Derive_This_Service_Variable_Name(string serviceId, string intended, string derived)
    {
        RequireTurkishCasing();
        ClientConfig config = CreateConfig(serviceId);
        Environment.SetEnvironmentVariable(intended, Endpoint);

        // Known AWS SDK culture bug: fails once the SDK derives the name with invariant casing (then delete this class).
        string? resolved;
        using (new CultureScope(Turkish))
        {
            Assert.Equal(derived, TransformServiceId.TransformServiceIdToEnvVariable(serviceId));
            config.RegionEndpoint = RegionEndpoint.EUCentral1;
            resolved = config.ServiceURL;
        }

        Assert.Equal(serviceId, config.ServiceId);
        Assert.Equal(string.Equals(intended, derived, StringComparison.Ordinal) ? Endpoint + "/" : null, resolved);
    }

    [Theory, MemberData(nameof(ProfileKeys))]
    public void Turkish_Culture_Should_Derive_This_Profile_Services_Key(string serviceId, string intended, string derived)
    {
        RequireTurkishCasing();
        ClientConfig config = CreateConfig(serviceId);
        config.Profile = _profiles.Write($"services = svc\n[services svc]\n{intended} =\n  endpoint_url = {Endpoint}");

        // Known AWS SDK culture bug: fails once the SDK derives the key with invariant casing (then delete this class).
        string? resolved;
        using (new CultureScope(Turkish))
        {
            Assert.Equal(derived, TransformServiceId.TransformServiceIdToConfigVariable(serviceId));
            config.RegionEndpoint = RegionEndpoint.EUCentral1;
            resolved = config.ServiceURL;
        }

        Assert.Equal(serviceId, config.ServiceId);
        Assert.Equal(string.Equals(intended, derived, StringComparison.Ordinal) ? Endpoint + "/" : null, resolved);
    }

    // Without Turkish casing data (for example invariant globalization mode), tr-TR casing is invariant and the bug cannot show.
    private static void RequireTurkishCasing()
    {
        if (!string.Equals("i".ToUpper(Turkish), "İ", StringComparison.Ordinal))
        {
            Assert.Skip("This runtime has no Turkish casing data, so the tr-TR casing bug cannot be reproduced here.");
        }
    }

    private ClientConfig CreateConfig(string serviceId)
    {
        ClientConfig config = serviceId switch
        {
            "S3" => new AmazonS3Config(),
            "IoT Data Plane" => new AmazonIotDataConfig(),
            "Kinesis" => new AmazonKinesisConfig(),
            _ => new AmazonCloudFormationConfig(),
        };
        config.Profile = _profiles.Write(string.Empty);
        config.IgnoreConfiguredEndpointUrls = false;

        return config;
    }
}
