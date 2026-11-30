#if !NETFRAMEWORK
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace LocalStack.Client.Integration.Tests;

/// <summary>
/// Guards the <c>TRACE</c> compilation symbol in every LocalStack.Client asset, read from the built assemblies' metadata, so
/// the <c>net472</c> asset is checked on any build machine. <c>Trace.TraceWarning</c> carries <c>[Conditional("TRACE")]</c>:
/// without the symbol the compiler drops the call, and the S3 bucket-region handler's one-time failsafe warning disappears.
/// A project-level <c>DefineConstants</c> assignment once removed it from the <c>net472</c> asset.
/// </summary>
public sealed class LibraryAssetTraceTests
{
    [Fact]
    public void Every_Library_Asset_Should_Keep_The_Failsafe_Trace_Warning()
    {
        string[] assets = typeof(LibraryAssetTraceTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
                                                        .Single(attribute => string.Equals(attribute.Key, "LocalStackClientAsset", StringComparison.Ordinal))
                                                        .Value!.Split(';', StringSplitOptions.RemoveEmptyEntries);

        Assert.Contains(assets, path => path.Contains($"{Path.DirectorySeparatorChar}net472{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
        foreach (string asset in assets)
        {
            Assert.True(File.Exists(asset), $"{asset} is not built; build the solution so every LocalStack.Client target framework exists.");
            Assert.True(CallsTraceWarning(asset), $"{asset} has no call to System.Diagnostics.Trace.TraceWarning: it was compiled without the TRACE symbol.");
        }
    }

    private static bool CallsTraceWarning(string path)
    {
        using FileStream stream = File.OpenRead(path);
        using var reader = new PEReader(stream);
        MetadataReader metadata = reader.GetMetadataReader();

        return metadata.MemberReferences.Select(metadata.GetMemberReference).Any(member =>
            metadata.StringComparer.Equals(member.Name, "TraceWarning") && member.Parent.Kind == HandleKind.TypeReference &&
            IsTrace(metadata, (TypeReferenceHandle)member.Parent));
    }

    private static bool IsTrace(MetadataReader metadata, TypeReferenceHandle handle)
    {
        TypeReference type = metadata.GetTypeReference(handle);
        return metadata.StringComparer.Equals(type.Name, "Trace") && metadata.StringComparer.Equals(type.Namespace, "System.Diagnostics");
    }
}
#endif
