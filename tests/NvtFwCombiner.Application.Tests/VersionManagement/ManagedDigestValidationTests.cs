// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.VersionManagement;

namespace NvtFwCombiner.Application.Tests.VersionManagement;

/// <summary>Preserves the digest input sets shared by managed-version admission boundaries.</summary>
public sealed class ManagedDigestValidationTests
{
    /// <summary>Exact-width lowercase ASCII hex cases for commits and SHA-256 digests.</summary>
    public static TheoryData<string?, int, bool> HexInputs => new()
    {
        { null, 40, false },
        { null, 64, false },
        { string.Empty, 64, false },
        { "0123456789abcdef0123456789abcdef01234567", 40, true },
        { "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", 64, true },
        { new string('a', 40), 64, false },
        { new string('a', 64), 40, false },
        { new string('a', 39), 40, false },
        { new string('a', 41), 40, false },
        { new string('a', 63), 64, false },
        { new string('a', 65), 64, false },
        { new string('A', 40), 40, false },
        { new string('A', 64), 64, false },
        { new string('g', 64), 64, false },
        { new string('a', 63) + " ", 64, false },
        { new string('a', 63) + "\n", 64, false },
    };

    /// <summary>Sharing admission preserves both widths and the lowercase ASCII alphabet.</summary>
    [Theory]
    [MemberData(nameof(HexInputs))]
    public void LowercaseHexPreservesExactWidthAndAlphabet(string? value, int length, bool expected)
    {
        Assert.Equal(expected, ManagedDistributionPayloadIdentity.IsLowerHex(value, length));
    }

    /// <summary>The Registry SHA-256 entry never admits a source commit as a digest.</summary>
    [Theory]
    [InlineData(40, false)]
    [InlineData(64, true)]
    public void Sha256EntryRetainsItsFixedWidth(int length, bool expected)
    {
        Assert.Equal(expected, UpdateSourceRegistrySnapshot.IsLowerSha256(new string('a', length)));
    }
}
