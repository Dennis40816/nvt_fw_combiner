// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Prevents retired General Merge default and request-lowering copies from returning.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    /// <summary>Selected sources share authoring defaults and request lowering.</summary>
    [Fact]
    public void GeneralMergeDefaultsAndRequestLoweringHaveOneOwner()
    {
        Assert.True(HasNoRetiredGeneralMergeCopies(ReadProductionSources()));
    }

    /// <summary>Retired entry names and duplicate request construction are rejected.</summary>
    [Theory]
    [InlineData("TryGetAuthoringDefaultCapacity(")]
    [InlineData("TryGetBuiltInV2StandardMergeAuthoringDefaultCapacity(")]
    [InlineData("new V2LogicalOutputCompileRequest(); new V2LogicalOutputCompileRequest();")]
    public void RestoredGeneralMergeCopyIsDetected(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Assert.False(HasNoRetiredGeneralMergeCopies(source));
    }

    private static bool HasNoRetiredGeneralMergeCopies(string source)
    {
        return CountOccurrences(source, "new V2LogicalOutputCompileRequest(") <= 1 &&
            !source.Contains("TryGetAuthoringDefaultCapacity(", StringComparison.Ordinal) &&
            !source.Contains("TryGetBuiltInV2StandardMergeAuthoringDefaultCapacity(", StringComparison.Ordinal);
    }
}
