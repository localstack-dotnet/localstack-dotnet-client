using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Amazon.Runtime;
using Amazon.Runtime.Internal;

namespace LocalStack.Client.Compat.Harness;

/// <summary>
/// Records the request an AWS SDK client would send and stops it before the SDK's HTTP handler, so no request leaves the
/// process. A loopback-only egress guard sits behind it, between it and the HTTP handler, as a second line.
/// </summary>
/// <remarks>
/// Installed through the SDK's public <see cref="RuntimePipelineCustomizerRegistry" />, which applies to every client the
/// process builds, including clients that AWS's own factory creates. The capture runs after endpoint resolution and
/// signing, so it sees the final target and the SigV4 credential scope.
/// </remarks>
internal static class RequestCapture
{
    public static void Install() => RuntimePipelineCustomizerRegistry.Instance.Register(new Customizer());

    private sealed class Customizer : IRuntimePipelineCustomizer
    {
        public string UniqueName => "LocalStack.Client.Compat.Harness.RequestCapture";

#if NETFRAMEWORK
        // The .NET Framework SDK sends through HttpWebRequest.
        public void Customize(Type type, RuntimePipeline pipeline)
        {
            pipeline.AddHandlerBefore<HttpHandler<System.IO.Stream>>(new GuardHandler());
            pipeline.AddHandlerBefore<GuardHandler>(new CaptureHandler());
        }
#else
        public void Customize(Type type, RuntimePipeline pipeline)
        {
            pipeline.AddHandlerBefore<HttpHandler<System.Net.Http.HttpContent>>(new GuardHandler());
            pipeline.AddHandlerBefore<GuardHandler>(new CaptureHandler());
        }
#endif
    }

    private sealed class CaptureHandler : PipelineHandler
    {
        private static Dictionary<string, string> Observe(IRequestContext requestContext)
        {
            IRequest request = requestContext.Request;
            Uri target = AmazonServiceClient.ComposeUrl(request);
            var observations = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["request.scheme"] = target.Scheme,
                ["request.host"] = target.Host,
                ["request.port"] = target.Port.ToString(CultureInfo.InvariantCulture),
                ["request.path"] = target.AbsolutePath,
            };

            request.Headers.TryGetValue("Authorization", out string? authorization);
            SigningScope.Add(observations, "request", SigningScope.FromAuthorization(authorization));

            if (string.Equals(request.RequestName, "PutBucketRequest", StringComparison.Ordinal))
            {
                observations["request.locationConstraint"] = LocationConstraint(request.Content);
            }

            return observations;
        }

        private static string LocationConstraint(byte[]? content)
        {
            if (content is null || content.Length == 0)
            {
                return Observation.None;
            }

            Match match = Regex.Match(Encoding.UTF8.GetString(content), "<LocationConstraint>(?<value>[^<]*)</LocationConstraint>", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));

            return match.Success ? match.Groups["value"].Value : Observation.None;
        }

        public override void InvokeSync(IExecutionContext executionContext) =>
            throw new RequestCapturedException(Observe(executionContext.RequestContext));

        public override Task<T> InvokeAsync<T>(IExecutionContext executionContext) =>
            throw new RequestCapturedException(Observe(executionContext.RequestContext));
    }

    private sealed class GuardHandler : PipelineHandler
    {
        private static void Guard(IRequestContext requestContext)
        {
            Uri target = requestContext.Request.Endpoint;
            IClientConfig config = requestContext.ClientConfig;
            bool proxied = !string.IsNullOrEmpty(config.ProxyHost);
            if ((!proxied && IsLoopback(target.Host)) || (proxied && IsLoopback(config.ProxyHost)))
            {
                return;
            }

            throw new InvalidOperationException(
                $"Egress guard: the {config.ServiceId} {requestContext.RequestName} request was not captured and targets a non-loopback host. It was stopped before any network I/O.");
        }

        private static bool IsLoopback(string host) =>
            string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) ||
            (IPAddress.TryParse(host.Trim('[', ']'), out IPAddress? address) && IPAddress.IsLoopback(address));

        public override void InvokeSync(IExecutionContext executionContext)
        {
            Guard(executionContext.RequestContext);
            base.InvokeSync(executionContext);
        }

        public override Task<T> InvokeAsync<T>(IExecutionContext executionContext)
        {
            Guard(executionContext.RequestContext);
            return base.InvokeAsync<T>(executionContext);
        }
    }
}
