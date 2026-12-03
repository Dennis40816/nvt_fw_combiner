// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Ratchets summary construction after the compiled projection is shared.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    /// <summary>Production retains the Application compiled projection, neutral declaration projection and failed V2 summary.</summary>
    [Fact]
    public void ProfileSummaryConstructionCopiesCanOnlyShrink()
    {
        string source = ReadProductionSources();

        Assert.True(SummaryConstructionCountIsAllowed(source));
    }

    /// <summary>A fourth constructor restores a removed summary copy and must fail the same ratchet.</summary>
    [Theory]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void ProfileSummaryConstructionRatchetRejectsAnotherCopy(int copies, bool allowed)
    {
        string source = string.Concat(Enumerable.Repeat("new CapabilityProfileSummary(", copies));

        Assert.Equal(allowed, SummaryConstructionCountIsAllowed(source));
    }

    private static bool SummaryConstructionCountIsAllowed(string source)
    {
        return CountOccurrences(source, "new CapabilityProfileSummary(") <= 3;
    }
}
