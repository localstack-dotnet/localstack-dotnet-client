using System;
using System.Collections.Generic;

namespace LocalStack.Client.Compatibility.Tests;

/// <summary>Orders row keys naturally: B4 before B10, and a row's variants (B4/blank-region) after the row.</summary>
internal sealed class RowKeyComparer : IComparer<string>
{
    public static readonly RowKeyComparer Instance = new();

    public int Compare(string? x, string? y)
    {
        (string prefix, int number, string suffix) a = Split(x ?? string.Empty);
        (string prefix, int number, string suffix) b = Split(y ?? string.Empty);
        int result = string.CompareOrdinal(a.prefix, b.prefix);
        if (result == 0)
        {
            result = a.number.CompareTo(b.number);
        }

        return result != 0 ? result : string.CompareOrdinal(a.suffix, b.suffix);
    }

    private static (string Prefix, int Number, string Suffix) Split(string key)
    {
        int digits = 0;
        while (digits < key.Length && !char.IsDigit(key[digits]))
        {
            digits++;
        }

        int end = digits;
        while (end < key.Length && char.IsDigit(key[end]))
        {
            end++;
        }

        int number = -1;
        for (int index = digits; index < end; index++)
        {
            number = (Math.Max(number, 0) * 10) + (key[index] - '0');
        }

        // Substring, not Remove: .NET Framework rejects Remove(startIndex) at the string length, which a key without digits reaches.
        return (key.Substring(0, digits), number, key.Substring(end));
    }
}
