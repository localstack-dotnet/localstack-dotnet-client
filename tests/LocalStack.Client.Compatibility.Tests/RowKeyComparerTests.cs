using System;
using System.Linq;
using Xunit;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>The natural order of row keys, including keys without a number, on every target framework.</summary>
public sealed class RowKeyComparerTests
{
    private static readonly string[] Unsorted = ["B10", "B4/blank-region", "B4", "B26"];

    [Fact]
    public void Row_Keys_Should_Sort_Numerically_With_Variants_After_Their_Row()
    {
        string[] sorted = Unsorted.OrderBy(key => key, RowKeyComparer.Instance).ToArray();

        Assert.Equal(["B4", "B4/blank-region", "B10", "B26"], sorted);
    }

    [Theory]
    [InlineData("unlisted")]
    [InlineData("")]
    public void Key_Without_Digits_Should_Compare_Without_Throwing(string key)
    {
        // .NET Framework's String.Remove rejects a start index at the string length, which a key without digits reaches.
        Assert.Equal(0, RowKeyComparer.Instance.Compare(key, key));
        Assert.True(RowKeyComparer.Instance.Compare("B4", key) > 0 == string.CompareOrdinal("B", key) > 0);
    }
}
