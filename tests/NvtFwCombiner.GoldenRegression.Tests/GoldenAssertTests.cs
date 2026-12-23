// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.GoldenRegression.Tests;

/// <summary>Checks that the firmware comparison stays strict and keeps its failure message free of bytes.</summary>
public sealed class GoldenAssertTests
{
    /// <summary>A byte difference fails with lengths and the first differing offset only.</summary>
    [Fact]
    public void ByteMismatchNamesLengthsAndFirstOffsetButNoByte()
    {
        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() =>
            GoldenAssert.AssertEqualsGolden([0xA1, 0xB2, 0xC3], [0xA1, 0xD4, 0xC3, 0xE5], "header"));

        Assert.Equal("Byte mismatch [header]: expected 3 bytes, actual 4 bytes, first difference at offset 0x1.", failure.Message);
    }

    /// <summary>Equal content passes, and a missing array still differs from an empty one.</summary>
    [Fact]
    public void EqualBytesPassAndAMissingArrayIsNotAnEmptyOne()
    {
        byte[]? missing = null;
        GoldenAssert.AssertEqualsGolden(new byte[] { 1, 2 }, new byte[] { 1, 2 });
        GoldenAssert.AssertEqualsGolden(missing, null);

        _ = Assert.Throws<InvalidOperationException>(() =>
            GoldenAssert.AssertEqualsGolden(missing, Array.Empty<byte>()));
    }

    /// <summary>A decoded value difference fails without showing either value.</summary>
    [Fact]
    public void ValueMismatchShowsNeitherValue()
    {
        GoldenAssert.AssertValueEqualsGolden(0xA1, 0xA1);

        InvalidOperationException failure = Assert.Throws<InvalidOperationException>(() =>
            GoldenAssert.AssertValueEqualsGolden(0xA1, 0xB2, "version"));

        Assert.Equal("Firmware value mismatch [version].", failure.Message);
    }
}
