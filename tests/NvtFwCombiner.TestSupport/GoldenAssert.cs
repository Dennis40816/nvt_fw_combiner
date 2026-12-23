// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Runtime.CompilerServices;

namespace NvtFwCombiner.TestSupport;

/// <summary>Compares firmware without printing it: this repository and its CI logs are public.</summary>
public static class GoldenAssert
{
    /// <summary>Requires equal lengths and bytes; a failure names only the lengths and the first differing offset.</summary>
    public static void AssertEqualsGolden(
        ReadOnlySpan<byte> expected,
        ReadOnlySpan<byte> actual,
        [CallerArgumentExpression(nameof(actual))] string label = "")
    {
        if (!expected.SequenceEqual(actual))
        {
            throw new InvalidOperationException(FormattableString.Invariant(
                $"Byte mismatch [{label}]: expected {expected.Length} bytes, actual {actual.Length} bytes, first difference at offset 0x{expected.CommonPrefixLength(actual):X}."));
        }
    }

    /// <summary>Like the span comparison, and also requires both arrays to be null or both to be present.</summary>
    public static void AssertEqualsGolden(
        byte[]? expected,
        byte[]? actual,
        [CallerArgumentExpression(nameof(actual))] string label = "")
    {
        if ((expected is null) != (actual is null))
        {
            throw new InvalidOperationException($"Byte mismatch [{label}]: only one side is null.");
        }

        AssertEqualsGolden(expected.AsSpan(), actual.AsSpan(), label);
    }

    /// <summary>Compares one value read from firmware without printing either side.</summary>
    public static void AssertValueEqualsGolden<T>(
        T expected,
        T actual,
        [CallerArgumentExpression(nameof(actual))] string label = "")
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException($"Firmware value mismatch [{label}].");
        }
    }
}
