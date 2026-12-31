using System.Runtime.CompilerServices;
using System.Threading.Tasks;

using Amazon.S3.Model;

namespace LocalStack.Client.Utils;

/// <summary>
/// Gives a new bucket the library's region on the S3 clients that the library builds with an explicit endpoint. The AWS SDK
/// signs with <c>AuthenticationRegion</c> but takes the bucket's region from the endpoint host or <c>AWS_REGION</c>, by design
/// (https://github.com/aws/aws-sdk-net/issues/4608), and the emulators reject a bucket whose region is not the signing region.
/// </summary>
/// <remarks>
/// The project compiles against AWSSDK.S3, but the package does not depend on it. Only <see cref="Handler" /> uses its types,
/// and only a pipeline of an S3 client gets one, so an application without AWSSDK.S3 never loads it.
/// </remarks>
internal static class S3BucketRegion
{
    private static readonly ConditionalWeakTable<IClientConfig, object> Tracked = new();
    private static readonly object Marker = new();
    private static readonly Lazy<bool> Registration = new(static () =>
    {
        RuntimePipelineCustomizerRegistry.Instance.Register(new Customizer());
        return true;
    });

    /// <summary>Marks an S3 configuration to which the library gave an explicit endpoint.</summary>
    internal static void Track(ClientConfig clientConfig)
    {
        if (IsS3(clientConfig) && Registration.Value)
        {
            Tracked.GetValue(clientConfig, static _ => Marker);
        }
    }

    internal static bool IsS3(ClientConfig clientConfig) => string.Equals(clientConfig.ServiceId, AwsServiceEndpointMetadata.S3.ServiceId, StringComparison.Ordinal);

    private sealed class Customizer : IRuntimePipelineCustomizer
    {
        public string UniqueName => "LocalStack.Client.S3BucketRegion";

        /// <summary>The name keeps the S3 types out of the pipelines of other clients. AddHandler puts the handler ahead of the SDK's own.</summary>
        public void Customize(Type type, RuntimePipeline pipeline)
        {
            for (var current = type; current is not null; current = current.BaseType)
            {
                if (string.Equals(current.FullName, "Amazon.S3.AmazonS3Client", StringComparison.Ordinal))
                {
                    pipeline.AddHandler(new Handler());
                    return;
                }
            }
        }
    }

    private sealed class Handler : PipelineHandler
    {
        public override void InvokeSync(IExecutionContext executionContext)
        {
            SetRegion(executionContext.RequestContext);
            base.InvokeSync(executionContext);
        }

        public override Task<T> InvokeAsync<T>(IExecutionContext executionContext)
        {
            SetRegion(executionContext.RequestContext);
            return base.InvokeAsync<T>(executionContext);
        }

        private static void SetRegion(IRequestContext context)
        {
            var region = context.ClientConfig.AuthenticationRegion;

            if (string.IsNullOrEmpty(region) || !Tracked.TryGetValue(context.ClientConfig, out _))
            {
                return;
            }

            switch (context.OriginalRequest)
            {
                case PutBucketRequest put:
                    SetRegion(put, region);
                    break;
                case DeleteBucketRequest delete:
                    SignWithTheClientRegion(delete);
                    break;
            }
        }

        /// <summary>The SDK's own rule for a request that chose no region, with the region that the client signs for.</summary>
        private static void SetRegion(PutBucketRequest request, string region)
        {
            if (request is { UseClientRegion: true, BucketRegion: null, PutBucketConfiguration: null or { Location: null, LocationConstraint: null } } &&
                string.IsNullOrEmpty(request.BucketRegionName))
            {
                request.BucketRegionName = region;
            }
        }

        /// <summary>For AWSSDK.S3 before 4.1.3.1, which signs this request for AWS_REGION.</summary>
        private static void SignWithTheClientRegion(DeleteBucketRequest request)
        {
            if (request.BucketRegion is null)
            {
                request.UseClientRegion = false;
            }
        }
    }
}
