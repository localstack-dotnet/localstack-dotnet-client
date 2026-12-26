using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace LocalStack.Client.Generators.Tests;

/// <summary>Shows what the generator writes, for one small application. The text is code in every application that uses the library.</summary>
public sealed class ApprovedRegistryTests
{
    /// <summary>Each class shows one form: with metadata and path style, without metadata, with a choice of configurations, and with none that fits.</summary>
    private const string Application = """
        namespace Shop {
            using Amazon.Runtime;
            using Amazon.Runtime.Internal;
            using Amazon.S3;
            public class OrderConfig : AmazonS3Config { }
            public class OrderClient : AmazonServiceClient {
                private static readonly OrderMetadata serviceMetadata = new OrderMetadata();
                public static IServiceMetadata Shown => serviceMetadata;
                public OrderClient(AWSCredentials credentials, OrderConfig clientConfig) : base(credentials, clientConfig) { }
            }
            public class OrderMetadata : IServiceMetadata {
                public string ServiceId => "Order";
                public System.Collections.Generic.IDictionary<string, string> OperationNameMapping { get; } = new System.Collections.Generic.Dictionary<string, string>();
            }
            public class ReportClient : AmazonServiceClient {
                public ReportClient(AWSCredentials credentials, OrderConfig clientConfig) : base(credentials, clientConfig) { }
                public ReportClient(AWSCredentials credentials, AmazonS3Config clientConfig) : base(credentials, clientConfig) { }
            }
            public class OtherNameClient : AmazonServiceClient {
                public OtherNameClient(AWSCredentials credentials, OrderConfig settings) : base(credentials, settings) { }
            }
        }
        """;

    [Fact]
    public async Task Generator_Should_Write_The_Approved_Registry()
    {
        var written = WithLineFeeds(Generate());

        // After an intended change, copy this file over ApprovedRegistry.txt and read the difference before the commit.
        await File.WriteAllTextAsync(Path.Combine(AppContext.BaseDirectory, "WrittenRegistry.txt"), written, TestContext.Current.CancellationToken);
        var approved = await ReadApprovedAsync();

        Assert.Equal(approved, written);
    }

    private static string Generate()
    {
        // What an application sees: .NET, the AWS SDK and the library, without the mock clients of our own tests.
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Where(path => !Path.GetFileName(path).StartsWith("LocalStack.Tests.", StringComparison.Ordinal))
            .Select(path => MetadataReference.CreateFromFile(path));
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary);
        var application = CSharpCompilation.Create("Shop", [CSharpSyntaxTree.ParseText(Application)], references, options);

        return CSharpGeneratorDriver.Create(new AwsRegistryGenerator()).RunGenerators(application).GetRunResult().GeneratedTrees.Single().ToString();
    }

    private static async Task<string> ReadApprovedAsync()
    {
        using var reader = new StreamReader(typeof(ApprovedRegistryTests).Assembly.GetManifestResourceStream("ApprovedRegistry.txt")!);
        var approved = await reader.ReadToEndAsync(TestContext.Current.CancellationToken);

        return WithLineFeeds(approved);
    }

    /// <summary>The generator ends a line as the system that builds does.</summary>
    private static string WithLineFeeds(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal);
}
