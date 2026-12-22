using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Amazon.Runtime;
using Amazon.Runtime.Internal;

namespace LocalStack.Client.Compat.Harness;

/// <summary>
/// Records the request an AWS SDK client would send and stops it before the SDK's HTTP handler, so no request leaves the
/// process. An egress guard sits behind it, between it and the HTTP handler, as a second line: it stops any request that
/// gets past the capture and makes the harness report a fault.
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
        /// <summary>The .NET Framework SDK sends through HttpWebRequest.</summary>
        public void Customize(Type type, RuntimePipeline pipeline)
        {
            pipeline.AddHandlerBefore<HttpHandler<Stream>>(new GuardHandler());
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
            var request = requestContext.Request;
            var target = AmazonServiceClient.ComposeUrl(request);
            var observations = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["request.scheme"] = target.Scheme,
                ["request.host"] = target.Host,
                ["request.port"] = target.Port.ToString(CultureInfo.InvariantCulture),
                ["request.path"] = target.AbsolutePath,
            };

            request.Headers.TryGetValue("Authorization", out var authorization);
            SigningScope.Add(observations, "request", SigningScope.FromAuthorization(authorization));

            if (string.Equals(request.RequestName, "PutBucketRequest", StringComparison.Ordinal))
            {
                observations["request.locationConstraint"] = LocationConstraint(Body(request));
            }

            return observations;
        }

        /// <summary>The SDK keeps an XML body either as bytes or as a seekable stream; the stream is rewound, as the request is never sent.</summary>
        private static byte[]? Body(IRequest request)
        {
            if (request.Content is { Length: > 0 } || request.ContentStream is not { CanSeek: true } stream)
            {
                return request.Content;
            }

            using var copy = new MemoryStream();
            stream.Position = 0;
            stream.CopyTo(copy);
            stream.Position = 0;
            return copy.ToArray();
        }

        private static string LocationConstraint(byte[]? content)
        {
            if (content is null || content.Length == 0)
            {
                return Observation.None;
            }

            var match = Regex.Match(Encoding.UTF8.GetString(content), "<LocationConstraint>(?<value>[^<]*)</LocationConstraint>", RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));

            return match.Success ? match.Groups["value"].Value : Observation.None;
        }

        public override void InvokeSync(IExecutionContext executionContext) =>
            throw new RequestCapturedException(Observe(executionContext.RequestContext));

        public override Task<T> InvokeAsync<T>(IExecutionContext executionContext) =>
            throw new RequestCapturedException(Observe(executionContext.RequestContext));
    }

    /// <summary>
    /// The second line: the capture handler runs first and stops every request, so any request that reaches this handler,
    /// to any host including a loopback one, is a harness fault. It throws before the HTTP handler, so nothing is sent.
    /// </summary>
    private sealed class GuardHandler : PipelineHandler
    {
        public override void InvokeSync(IExecutionContext executionContext) => throw Blocked(executionContext.RequestContext);

        public override Task<T> InvokeAsync<T>(IExecutionContext executionContext) => throw Blocked(executionContext.RequestContext);

        private static EgressBlockedException Blocked(IRequestContext requestContext)
        {
            var target = requestContext.Request.Endpoint;
            var config = requestContext.ClientConfig;
            var proxy = string.IsNullOrEmpty(config.ProxyHost) ? string.Empty : $" through the proxy {config.ProxyHost}:{config.ProxyPort.ToString(CultureInfo.InvariantCulture)}";

            return new EgressBlockedException(
                $"Egress guard: the {config.ServiceId} {requestContext.RequestName} request to {target.Host}:{target.Port.ToString(CultureInfo.InvariantCulture)}{proxy} was not captured. It was stopped before any network I/O.");
        }
    }
}
