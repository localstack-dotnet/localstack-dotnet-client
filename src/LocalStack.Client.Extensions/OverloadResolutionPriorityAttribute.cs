#if NETSTANDARD2_0
namespace System.Runtime.CompilerServices;

// C# 13 callers also consume the netstandard2.0 asset on earlier runtimes.
[AttributeUsage(AttributeTargets.Method)]
internal sealed class OverloadResolutionPriorityAttribute(int priority) : Attribute
{
    public int Priority { get; } = priority;
}
#endif
