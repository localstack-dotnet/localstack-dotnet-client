using System.Reflection.Emit;
using Trace = System.Diagnostics.Trace;

namespace LocalStack.Client.Integration.Tests;

/// <summary>Checks the trace call in the LocalStack.Client assembly loaded by this test process.</summary>
public sealed class LibraryAssetTraceTests
{
    [Fact]
    public void The_Loaded_Library_Asset_Should_Keep_The_Failsafe_Trace_Warning()
    {
        Assembly library = typeof(Session).Assembly;
        System.Type? handler = library.GetType("LocalStack.Client.Utils.S3BucketRegion+Handler");
        MethodInfo? method = handler?.GetMethod("WarnMissingMember", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.NotNull(method);

        byte[]? il = method.GetMethodBody()?.GetILAsByteArray();
        Assert.NotNull(il);
        Assert.True(ReferencesTraceWarning(method.Module, il),
            $"{library.Location} has no failsafe call to System.Diagnostics.Trace.TraceWarning. Check the TRACE compilation symbol.");
    }

    private static bool ReferencesTraceWarning(Module module, byte[] il)
    {
        // An external method call has a four-byte MemberRef token (metadata table 0x0A).
        for (int offset = 0; offset < il.Length - sizeof(int); offset++)
        {
            if (il[offset] != OpCodes.Call.Value || il[offset + sizeof(int)] != 0x0A)
            {
                continue;
            }

            try
            {
                MethodBase? target = module.ResolveMethod(BitConverter.ToInt32(il, offset + 1));
                if (target is not null && target.DeclaringType == typeof(Trace) && string.Equals(target.Name, nameof(Trace.TraceWarning), StringComparison.Ordinal))
                {
                    return true;
                }
            }
            catch (ArgumentException)
            {
                // Bytes in another instruction's operand can look like a call but have no valid member token.
                continue;
            }
        }

        return false;
    }
}
