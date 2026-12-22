// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Guards the removed script-specific overlap selector against returning beside the shared failure owner.</summary>
public sealed class ExclusiveMergeOwnershipTests
{
    private const string RemovedSelector = ".Select(static issue => issue.ExclusiveMergeOverlap)";

    /// <summary>The script path has zero copies of the removed independent overlap selector.</summary>
    [Fact]
    public void ScriptOverlapSelectorCopyCountRemainsZero()
    {
        string scripts = ReadText("src/NvtFwCombiner.Application/Composition/CompositionRunService.UserScripts.cs");

        Assert.Equal(0, CountOccurrences(scripts, RemovedSelector));
    }

    /// <summary>The zero-copy ratchet detects the actual removed selector as a negative control.</summary>
    [Fact]
    public void SelectorRatchetDetectsTheRemovedCopy()
    {
        string duplicate = "mapping?.Issues.Select(static issue => issue.ExclusiveMergeOverlap)";

        Assert.NotEqual(0, CountOccurrences(duplicate, RemovedSelector));
    }
}
