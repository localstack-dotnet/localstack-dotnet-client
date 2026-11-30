using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace LocalStack.Client.Utils;

/// <summary>
/// Gives S3 bucket requests the library's region on the S3 clients the library builds with an explicit endpoint (ADR 0005;
/// rows B27 and B28 of <c>docs/reference/endpoint-behavior.md</c>). With a <c>ServiceURL</c>, the AWS SDK's <c>AmazonS3PreMarshallHandler</c> takes the bucket region from the
/// endpoint host or the ambient region, never from <c>AuthenticationRegion</c>: PutBucket then sends no or the wrong location
/// constraint, and DeleteBucket signs with the ambient region.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Track" /> marks the configuration of such a client and registers, once per process and before the client is
/// built, a pipeline customizer that adds <see cref="Handler" /> as the outermost handler of every S3 client, so it runs
/// before the SDK's pre-marshall handler. The handler changes only marked configurations, only for one call, and restores
/// the request afterwards. It mirrors the SDK's own rule: a request that chose a region, or opted out with
/// <c>UseClientRegion = false</c>, is left alone. Every other S3 client, including the application's own, passes through.
/// </para>
/// <para>
/// Failsafe: when an <c>AWSSDK.S3</c> member it needs is missing or changed, the handler stops changing requests, so the
/// AWS SDK's own behavior applies, and the handler attempts one <see cref="Trace.TraceWarning(string, object[])" /> line per
/// process. A trace listener failure is ignored. Remove the handler when the SDK takes the bucket region from <c>AuthenticationRegion</c> or the signing region
/// with an explicit endpoint; the contract test <c>Sdk_Should_Still_Ignore_AuthenticationRegion_For_The_PutBucket_Region</c>
/// fails when it does.
/// </para>
/// </remarks>
internal static class S3BucketRegion
{
    private const string S3ClientTypeName = "Amazon.S3.AmazonS3Client";
    private const string PutBucketRequestTypeName = "Amazon.S3.Model.PutBucketRequest";
    private const string DeleteBucketRequestTypeName = "Amazon.S3.Model.DeleteBucketRequest";

    private static readonly ConditionalWeakTable<IClientConfig, object> Tracked = new();
    private static readonly object Marker = new();
#if NET9_0_OR_GREATER
    private static readonly Lock RegistrationGate = new();
#else
    private static readonly object RegistrationGate = new();
#endif
    private static volatile bool _registered;
    private static int _disabled;

    /// <summary>The members seam; tests replace it to simulate a changed <c>AWSSDK.S3</c>.</summary>
#if NET10_0_OR_GREATER
    internal static IS3BucketRequestMembers Members { get; set; } = new S3BucketRequestAccessors();
#else
    internal static IS3BucketRequestMembers Members { get; set; } = new S3BucketRequestReflection();
#endif

    /// <summary>Marks an S3 configuration that has an explicit endpoint and an <c>AuthenticationRegion</c> from the library.</summary>
    internal static void Track(ClientConfig clientConfig)
    {
        if (!string.Equals(clientConfig.ServiceId, AwsServiceEndpointMetadata.S3.ServiceId, StringComparison.Ordinal))
        {
            return;
        }

        if (!_registered)
        {
            lock (RegistrationGate)
            {
                if (!_registered)
                {
                    RuntimePipelineCustomizerRegistry.Instance.Register(new Customizer());
                    _registered = true;
                }
            }
        }

        Tracked.GetValue(clientConfig, _ => Marker);
    }

    /// <summary>Re-arms the failsafe after a test that simulated a missing member.</summary>
    internal static void ResetFailsafe() => Volatile.Write(ref _disabled, 0);

    private static bool DerivesFrom(Type? type, string fullName)
    {
        for (; type is not null; type = type.BaseType)
        {
            if (string.Equals(type.FullName, fullName, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private sealed class Customizer : IRuntimePipelineCustomizer
    {
        public string UniqueName => "LocalStack.Client.S3BucketRegion";

        // AddHandler puts the handler at the top of the pipeline, ahead of the SDK's pre-marshall handler.
        public void Customize(Type type, RuntimePipeline pipeline)
        {
            if (DerivesFrom(type, S3ClientTypeName))
            {
                pipeline.AddHandler(new Handler());
            }
        }
    }

    private sealed class Handler : PipelineHandler
    {
        // Returns how to restore the request after the call, or null when the request is left alone.
        private static Action? Apply(IRequestContext requestContext)
        {
            IClientConfig config = requestContext.ClientConfig;
            string? region = config.AuthenticationRegion;
            object request = requestContext.OriginalRequest;
            if (Volatile.Read(ref _disabled) != 0 || string.IsNullOrEmpty(region) || !Tracked.TryGetValue(config, out _))
            {
                return null;
            }

            IS3BucketRequestMembers members = Members;
            Type requestType = request.GetType();
            if (DerivesFrom(requestType, PutBucketRequestTypeName))
            {
                if (!members.TryGetPutBucket(request, out bool useClientRegion, out string? original, out bool regionChosen))
                {
                    return Disable("PutBucketRequest.UseClientRegion, BucketRegion, BucketRegionName or PutBucketConfiguration.Location/LocationConstraint");
                }

                if (!useClientRegion || regionChosen)
                {
                    return null;
                }

                // The SDK's marshaller maps us-east-1 to no constraint and eu-west-1 to EU, as it does for the client region.
                return members.TrySetPutBucketRegionName(request, region) ? () => members.TrySetPutBucketRegionName(request, original) : Disable("PutBucketRequest.BucketRegionName");
            }

            if (DerivesFrom(requestType, DeleteBucketRequestTypeName))
            {
                if (!members.TryGetDeleteBucket(request, out bool useClientRegion, out bool regionChosen))
                {
                    return Disable("DeleteBucketRequest.UseClientRegion or BucketRegion");
                }

                if (!useClientRegion || regionChosen)
                {
                    return null;
                }

                // Without a bucket region the request signs with AuthenticationRegion instead of a region from the URL or the environment.
                return members.TrySetDeleteBucketUseClientRegion(request, value: false)
                    ? () => members.TrySetDeleteBucketUseClientRegion(request, value: true)
                    : Disable("DeleteBucketRequest.UseClientRegion");
            }

            return null;
        }

        private static Action? Disable(string member)
        {
            if (Interlocked.Exchange(ref _disabled, 1) == 0)
            {
                WarnMissingMember(member);
            }

            return null;
        }

        // slopwatch-ignore: SW002 EP-9a.2 requires a catch-all for this best-effort trace write.
        [SuppressMessage("Design", "CA1031:Do not catch general exception types",
                         Justification = "EP-9a.2: the failsafe's one-time signal must never fail the request; trace listeners may throw any exception type.")]
        private static void WarnMissingMember(string member)
        {
            try
            {
                Trace.TraceWarning(
                    "LocalStack.Client: AWSSDK.S3 no longer has {0} as expected, so S3 bucket requests now get their region from the AWS SDK alone. " +
                    "Set PutBucketRequest.BucketRegionName yourself, and report this at https://github.com/localstack-dotnet/localstack-dotnet-client/issues.",
                    member);
            }
            // slopwatch-ignore: SW003 A trace listener failure must leave the disarmed handler and the request alone.
            catch
            {
                // The handler is already disarmed. Continue the request with the SDK's own behavior.
            }
        }

        public override void InvokeSync(IExecutionContext executionContext)
        {
            Action? restore = Apply(executionContext.RequestContext);
            try
            {
                base.InvokeSync(executionContext);
            }
            finally
            {
                restore?.Invoke();
            }
        }

        public override async Task<T> InvokeAsync<T>(IExecutionContext executionContext)
        {
            Action? restore = Apply(executionContext.RequestContext);
            try
            {
                return await base.InvokeAsync<T>(executionContext).ConfigureAwait(false);
            }
            finally
            {
                restore?.Invoke();
            }
        }
    }
}
