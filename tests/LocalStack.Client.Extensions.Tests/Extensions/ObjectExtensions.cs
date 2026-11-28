using System.Diagnostics.CodeAnalysis;

namespace LocalStack.Client.Extensions.Tests.Extensions;

// slopwatch-ignore: SW002 Functional tests call this extension across assemblies; remove when they no longer reference it.
[SuppressMessage("Design", "CA1515:Consider making public types internal", Justification = "The functional test assembly calls this extension through its project reference.")]
public static class ObjectExtensions
{
    public static bool DeepEquals(this object obj1, object obj2)
    {
        string obj1Ser = JsonSerializer.Serialize(obj1);
        string obj2Ser = JsonSerializer.Serialize(obj2);

        return string.Equals(obj1Ser, obj2Ser, StringComparison.Ordinal);
    }
}
