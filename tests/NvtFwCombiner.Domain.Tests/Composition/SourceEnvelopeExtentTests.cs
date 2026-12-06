// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Domain.Tests.Composition;

/// <summary>Checks that source extent never grows merely because another selected input extends the output.</summary>
public sealed class SourceEnvelopeExtentTests
{
    /// <summary>The captured source length is distinct from output length and defaults to the legacy common length.</summary>
    [Theory]
    [InlineData(null, 32)]
    [InlineData(16L, 16L)]
    public void CapturedSourceLengthIsAnIndependentFact(long? sourceLength, long expected)
    {
        SourceEnvelopeExtent envelope = new("source", "root", "map", 16, 32, [16], "LENGTH_WARNING", sourceLength);

        Assert.Equal(expected, envelope.ActualSourceLength);
        Assert.Equal(32, envelope.ActualOutputLength);
        Assert.Equal(16, envelope.LayoutTemplateCapacity);
    }

    /// <summary>Empty sources and sources longer than their output cannot be represented as an admitted envelope.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(33)]
    public void InvalidSourceExtentIsRefused(long sourceLength)
    {
        _ = Assert.ThrowsAny<ArgumentException>(() => new SourceEnvelopeExtent(
            "source", "root", "map", 16, 32, [16], "LENGTH_WARNING", sourceLength));
    }
}
