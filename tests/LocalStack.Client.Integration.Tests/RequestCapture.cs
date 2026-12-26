using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Amazon.Runtime.Internal;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// Stops SDK requests right after signing and records them, so nothing is sent. It works on every target framework, including
/// <c>net472</c>, whose SDK has no <c>HttpClientFactory</c>.
/// </summary>
/// <remarks>
/// A handler placed after the SDK's <c>Signer</c> in every client built after the first instance exists; it acts only inside
/// <see cref="CaptureAsync" /> or <see cref="RunAsync" /> of an instance (an <see cref="AsyncLocal{T}" />), and passes
/// every other request through.
/// </remarks>
internal sealed class RequestCapture : IDisposable
{
    public const string StoppedMessage = "Captured after signing; not sent.";

    private static readonly AsyncLocal<RequestCapture?> Active = new();

    private readonly List<CapturedRequest> _requests = [];

    static RequestCapture()
    {
        RuntimePipelineCustomizerRegistry.Instance.Register(new Customizer());
    }

    /// <summary>How many requests reached the capture point while this instance was active.</summary>
    public int Requests
    {
        get
        {
            lock (_requests)
            {
                return _requests.Count;
            }
        }
    }

    public void Dispose()
    {
        lock (_requests)
        {
            _requests.Clear();
        }
    }

    /// <summary>Runs one SDK call, which must reach the capture point, and returns what it would have sent.</summary>
    public async Task<CapturedRequest> CaptureAsync(Func<Task> call)
    {
        int before = Requests;
        NotSupportedException stopped = await Assert.ThrowsAsync<NotSupportedException>(() => RunAsync(call)).ConfigureAwait(false);
        Assert.Equal(StoppedMessage, stopped.Message);
        lock (_requests)
        {
            Assert.True(_requests.Count > before, "The capture point saw no request.");
            return _requests[_requests.Count - 1];
        }
    }

    /// <summary>Runs one SDK call with this instance active and lets its exception, if any, propagate.</summary>
    public async Task RunAsync(Func<Task> call)
    {
        Active.Value = this;
        try
        {
            await call().ConfigureAwait(false);
        }
        finally
        {
            Active.Value = null;
        }
    }

    private void Record(IRequest request)
    {
        string body = request.Content is { } content ? Encoding.UTF8.GetString(content) : ReadSeekable(request.ContentStream);
        string authorization = request.Headers.TryGetValue("Authorization", out string? value) ? value : string.Empty;
        Match scope = CredentialScope.Match(authorization);
        var captured = new CapturedRequest(AmazonServiceClient.ComposeUrl(request).AbsoluteUri,
            LocationConstraint.Matches(body).Cast<Match>().Select(match => match.Groups["value"].Value).ToList(), scope.Success ? scope.Groups["region"].Value : null,
            scope.Success ? scope.Groups["key"].Value : null);
        lock (_requests)
        {
            _requests.Add(captured);
        }
    }

    private static string ReadSeekable(Stream? stream)
    {
        if (stream is not { CanSeek: true })
        {
            return string.Empty;
        }

        long position = stream.Position;
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, bufferSize: 4096, leaveOpen: true);
        string text = reader.ReadToEnd();
        stream.Position = position;
        return text;
    }

    private static readonly Regex LocationConstraint = new("<LocationConstraint>(?<value>[^<]*)</LocationConstraint>", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));

    private static readonly Regex CredentialScope = new("Credential=(?<key>[^/]+)/[0-9]{8}/(?<region>[^/]+)/[^/]+/aws4_request", RegexOptions.CultureInvariant | RegexOptions.ExplicitCapture, TimeSpan.FromSeconds(1));

    private sealed class Customizer : IRuntimePipelineCustomizer
    {
        public string UniqueName => "LocalStack.Client.Integration.Tests.RequestCapture";

        public void Customize(System.Type type, RuntimePipeline pipeline) => pipeline.AddHandlerAfter<Signer>(new Handler());
    }

    private sealed class Handler : PipelineHandler
    {
        public override void InvokeSync(IExecutionContext executionContext)
        {
            Stop(executionContext);
            base.InvokeSync(executionContext);
        }

        public override Task<T> InvokeAsync<T>(IExecutionContext executionContext)
        {
            Stop(executionContext);
            return base.InvokeAsync<T>(executionContext);
        }

        private static void Stop(IExecutionContext executionContext)
        {
            if (Active.Value is { } capture)
            {
                capture.Record(executionContext.RequestContext.Request);
                throw new NotSupportedException(StoppedMessage);
            }
        }
    }
}
