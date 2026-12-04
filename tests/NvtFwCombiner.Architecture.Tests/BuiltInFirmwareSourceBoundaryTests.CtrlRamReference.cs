// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Keeps CtrlRAM reference admission in its shared route owner.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    /// <summary>The removed source-local length selectors cannot return beside the shared selector.</summary>
    [Theory]
    [InlineData("IcBuiltInFirmwareSource.CtrlRam.cs", "matches.Max(")]
    [InlineData("IcBuiltInFirmwareSource.CtrlRam.cs", "match.Selection.Layout.Size.Length == referenceLength")]
    [InlineData("IcBuiltInFirmwareSource.CtrlRam.cs", "CtrlRAM reference requires one declared branch")]
    [InlineData("CanonicalDynamicRouteInventory.cs", "maps.Max(")]
    [InlineData("CanonicalDynamicRouteInventory.cs", "candidate.CapacityBytes == referenceLength")]
    public void CtrlRamSourcesCannotRestoreInlineReferenceLengthSelection(string fileName, string removedCopy)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(removedCopy);
        string source = ReadText("src/NvtFwCombiner.Infrastructure/Composition/" + fileName);

        Assert.Equal(0, CountOccurrences(source, removedCopy));
        // Restoring a removed expression must violate the same zero-copy bound.
        Assert.Equal(1, CountOccurrences(source + removedCopy, removedCopy));
    }
}
