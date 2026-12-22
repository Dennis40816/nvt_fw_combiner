// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Architecture.Tests;

/// <summary>Keeps firmware-version validation inside the existing compiler owner.</summary>
public sealed partial class BuiltInFirmwareSourceBoundaryTests
{
    /// <summary>Neither publication dispatch nor runtime identity binding may reintroduce an edit-specific gate.</summary>
    [Theory]
    [InlineData("src/NvtFwCombiner.Infrastructure/Composition/IcBuiltInFirmwareRouteCompilation.PublishedPlan.cs")]
    [InlineData("src/NvtFwCombiner.Profiles/IcFiles/IcPublishedPlanBinding.Runtime.cs")]
    public void StandardVersionAdmissionExclusionCountStaysZero(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        Assert.Equal(0, CountOccurrences(ReadText(path), "FirmwareVersionEdit"));
    }

    /// <summary>The removed blanket exclusion exceeds the same zero-copy bound.</summary>
    [Fact]
    public void StandardVersionAdmissionCountDetectsRemovedExclusion()
    {
        Assert.NotEqual(0, CountOccurrences("if (request.FirmwareVersionEdit is not null) { return refused; }", "FirmwareVersionEdit"));
    }
}
