using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Reflection;
using Amazon.Runtime;
using Amazon.Runtime.Endpoints;
using Amazon.S3;
using Amazon.S3.Model;

namespace LocalStack.Client.Compat.Harness;

/// <summary>Reads the observable state of a client: its configuration, its resolved endpoint and an S3 presigned URL.</summary>
/// <remarks>
/// Every value is a string so the comparer can diff the two harnesses field by field. Reading <c>ServiceURL</c> and
/// <c>RegionEndpoint</c> can make the SDK resolve defaults, so both harnesses read the fields in the same order, after the
/// scenario's action and capture.
/// </remarks>
internal static class Observation
{
    public const string None = "<none>";

    private static readonly Uri ProxyProbe = new UriBuilder(Uri.UriSchemeHttp, "proxy-probe.invalid").Uri;

    public static void AddConfig(IDictionary<string, string> observations, IClientConfig clientConfig)
    {
        var config = (ClientConfig)clientConfig;
        observations["config.serviceUrl"] = config.ServiceURL ?? None;
        observations["config.regionEndpoint"] = config.RegionEndpoint?.SystemName ?? None;
        observations["config.authenticationRegion"] = config.AuthenticationRegion ?? None;
        observations["config.proxy"] = Proxy(config);
        observations["config.useHttp"] = Flag(config.UseHttp);
        observations["config.useFipsEndpoint"] = Flag(config.UseFIPSEndpoint);
        observations["config.useDualstackEndpoint"] = Flag(config.UseDualstackEndpoint);
        observations["config.disableHostPrefixInjection"] = Flag(config.DisableHostPrefixInjection);
        if (config is AmazonS3Config s3Config)
        {
            observations["config.forcePathStyle"] = Flag(s3Config.ForcePathStyle);
        }
    }

    /// <summary>Resolves the endpoint for a request type no endpoint rule knows, so no operation-specific input applies.</summary>
    public static void AddEndpoint(IDictionary<string, string> observations, AmazonServiceClient client)
    {
        MethodInfo? determine = client.GetType().GetMethod("DetermineServiceOperationEndpoint", [typeof(AmazonWebServiceRequest)]);
        if (determine is null)
        {
            observations["endpoint.url"] = "<no DetermineServiceOperationEndpoint>";
            return;
        }

        try
        {
            var endpoint = (Endpoint)determine.Invoke(client, [new EndpointProbeRequest()])!;
            observations["endpoint.url"] = endpoint.URL;
        }
        catch (TargetInvocationException exception)
        {
            observations["endpoint.url"] = "error: " + Describe(exception.InnerException ?? exception);
        }
    }

    /// <summary>Presigns an S3 GET with the client's own defaults; presigning never sends a request.</summary>
    public static void AddPresignedUrl(IDictionary<string, string> observations, AmazonServiceClient client)
    {
        string url;
        try
        {
            url = ((IAmazonS3)client).GetPreSignedURL(new GetPreSignedUrlRequest
            {
                BucketName = "compat-bucket",
                Key = "compat-key",
                Expires = DateTime.UtcNow.AddMinutes(15),
            });
        }
        catch (Exception exception)
        {
            observations["presign.outcome"] = Describe(exception);
            return;
        }

        var presigned = new Uri(url);
        observations["presign.outcome"] = "ok";
        observations["presign.scheme"] = presigned.Scheme;
        observations["presign.host"] = presigned.Host;
        observations["presign.port"] = presigned.Port.ToString(CultureInfo.InvariantCulture);
        observations["presign.path"] = presigned.AbsolutePath;
        string? credential = presigned.Query.TrimStart('?').Split('&')
                                      .Where(pair => pair.StartsWith("X-Amz-Credential=", StringComparison.Ordinal))
                                      .Select(pair => Uri.UnescapeDataString(pair.Remove(0, "X-Amz-Credential=".Length)))
                                      .FirstOrDefault();
        SigningScope.Add(observations, "presign", SigningScope.FromCredential(credential));
    }

    /// <summary>The exception chain's types and the innermost message, which is what a caller can observe.</summary>
    public static string Describe(Exception exception)
    {
        var types = new List<string>();
        Exception current = exception;
        types.Add(current.GetType().FullName!);
        while (current.InnerException is not null)
        {
            current = current.InnerException;
            types.Add(current.GetType().FullName!);
        }

        return string.Join(" > ", types) + ": " + current.Message;
    }

    private static string Flag(bool value) => value ? "true" : "false";

    private static string Proxy(ClientConfig config)
    {
        var proxy = config.GetWebProxy();
        Uri? address = proxy?.GetProxy(ProxyProbe);

        return address is null || address == ProxyProbe ? None : address.AbsoluteUri;
    }

    /// <summary>A request type that no service's endpoint rules map, so endpoint resolution uses the client configuration only.</summary>
    private sealed class EndpointProbeRequest : AmazonWebServiceRequest;
}
