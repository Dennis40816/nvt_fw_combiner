// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Security.Cryptography;
using System.Text.Json;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Reports complete byte differences without exposing firmware contents.</summary>
public sealed partial class IcRuleOutputBytesTests
{
    /// <summary>A matching prefix cannot hide a changed or missing final output byte.</summary>
    [Fact]
    public void FullOutputDiagnosticsCountChangedAndMissingTailBytes()
    {
        byte[] expected = [1, 2, 3, 4, 5];
        byte[] actual = [1, 9, 3, 8];

        string detail = DescribeDifferences(expected, actual);

        Assert.Contains("first=0x1", detail, StringComparison.Ordinal);
        Assert.Contains("differing-bytes=3", detail, StringComparison.Ordinal);
        Assert.Contains("[0x1,0x2)", detail, StringComparison.Ordinal);
        Assert.Contains("[0x3,0x5)", detail, StringComparison.Ordinal);
    }

    /// <summary>The diagnostic truncates printed ranges while still counting all differing bytes.</summary>
    [Fact]
    public void FullOutputDiagnosticsLimitRangesWithoutTruncatingCount()
    {
        byte[] expected = new byte[20];
        byte[] actual = [1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0, 1, 0];

        string detail = DescribeDifferences(expected, actual);

        Assert.Contains("differing-bytes=10", detail, StringComparison.Ordinal);
        Assert.Contains("range-count=10", detail, StringComparison.Ordinal);
        Assert.Contains("[0xE,0xF)", detail, StringComparison.Ordinal);
        Assert.DoesNotContain("[0x10,0x11)", detail, StringComparison.Ordinal);
    }

    /// <summary>Product equality cannot hide a baseline hash mismatch or a baseline length mismatch.</summary>
    [Fact]
    public void FrozenCaptureRejectsChangedHashAndLength()
    {
        byte[] bytes = [1, 2, 3];
        using JsonDocument wrongHash = JsonDocument.Parse("{\"size\":3,\"sha256\":\"wrong\"}");
        using JsonDocument wrongLength = JsonDocument.Parse($"{{\"size\":2,\"sha256\":\"{Hash(bytes)}\"}}");

        Assert.False(MatchesCapture(wrongHash.RootElement, bytes));
        Assert.False(MatchesCapture(wrongLength.RootElement, bytes));
    }

    private static bool MatchesCapture(JsonElement expected, byte[] actual)
    {
        return expected.GetProperty("size").GetInt64() == actual.LongLength &&
            string.Equals(Text(expected, "sha256"), Hash(actual), StringComparison.Ordinal);
    }

    private static string Hash(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private static string DescribeDifferences(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual)
    {
        int limit = Math.Max(expected.Length, actual.Length);
        int first = -1;
        int count = 0;
        int rangeCount = 0;
        int start = -1;
        List<string> ranges = [];
        for (int offset = 0; offset < limit; offset++)
        {
            bool different = offset >= expected.Length || offset >= actual.Length || expected[offset] != actual[offset];
            if (different)
            {
                count++;
                if (first < 0)
                {
                    first = offset;
                }
                if (start < 0)
                {
                    start = offset;
                    rangeCount++;
                }
            }
            else if (start >= 0)
            {
                AddDifferenceRange(ranges, start, offset);
                start = -1;
            }
        }
        if (start >= 0)
        {
            AddDifferenceRange(ranges, start, limit);
        }
        string position = first < 0 ? "none" : $"0x{first:X}";
        return $"product-vs-ic output-image first={position}; differing-bytes={count}; " +
            $"range-count={rangeCount}; half-open-ranges={string.Join(",", ranges)}";
    }

    private static void AddDifferenceRange(List<string> ranges, int start, int end)
    {
        if (ranges.Count < 8)
        {
            ranges.Add($"output-image[0x{start:X},0x{end:X})");
        }
    }
}
