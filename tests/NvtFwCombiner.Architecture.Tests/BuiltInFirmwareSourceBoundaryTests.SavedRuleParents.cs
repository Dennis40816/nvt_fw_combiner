// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Guards the shared Saved Rule input-policy projection.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    /// <summary>Only the shared projector constructs Saved Rule input policies.</summary>
    [Fact]
    public void SavedRuleInputPolicyCopiesCanOnlyShrink()
    {
        Assert.True(InputPolicyConstructionIsAllowed(ReadProductionSources()));
    }

    /// <summary>A second constructor restores the removed projection copy.</summary>
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void SavedRuleInputPolicyRatchetRejectsAnotherCopy(int copies, bool allowed)
    {
        string source = string.Concat(Enumerable.Repeat("new SavedRuleV2ParentInputPolicy(", copies));
        Assert.Equal(allowed, InputPolicyConstructionIsAllowed(source));
    }

    private static bool InputPolicyConstructionIsAllowed(string source)
    {
        return CountOccurrences(source, "new SavedRuleV2ParentInputPolicy(") <= 1;
    }
}
