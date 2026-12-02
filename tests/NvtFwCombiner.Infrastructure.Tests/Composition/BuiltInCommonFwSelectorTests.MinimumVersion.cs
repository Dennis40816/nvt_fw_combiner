// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Composition;

namespace NvtFwCombiner.Infrastructure.Tests.Composition;

public sealed partial class BuiltInCommonFwSelectorTests
{
    /// <summary>Every raised IC floor refuses the last 1.x version with the existing typed issue.</summary>
    [Theory]
    [InlineData("NT51919")]
    [InlineData("NT51929")]
    [InlineData("NT51932")]
    [InlineData("NT51950")]
    [InlineData("NT51951")]
    public void DeclaredMinimumRefusesCommon1xBeforeSelectingAnyData(string icId)
    {
        Assert.False(BuiltInCommonFwSelector.TrySelect(icId, true, "1.255.255",
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));

        Assert.Null(selection);
        Assert.Equal(new CompositionIssue(CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported,
            $"{icId} Common FW 1.255.255 is below the minimum supported version 2.0.0.", "postbuild"), issue);
        Assert.Null(BuiltInCommonFwSelector.FindTpFlashMap(icId, "1.255.255", out string? displayIssue));
        Assert.Equal(issue!.Message, displayIssue);
    }

    /// <summary>Boundary and patch versions retain the original profile and map.</summary>
    [Theory]
    [InlineData("2.0.0")]
    [InlineData("2.0.1")]
    public void Nt51932AtAndAboveMinimumSelectsTheOriginalMap(string version)
    {
        Assert.True(BuiltInCommonFwSelector.TrySelect("NT51932", true, version,
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));

        Assert.Null(issue);
        Assert.NotNull(selection!.PostbuildProfile);
        Assert.True(BuiltInTpFlashMapCatalog.TryFind("NT51932", out TpFlashMapProfile? map));
        Assert.Same(map, selection.TpFlashMap);
    }

    /// <summary>Unreadable metadata still selects the sole profile and map.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    public void Nt51932UnreadableVersionDoesNotIntroduceARefusal(string? version)
    {
        Assert.True(BuiltInCommonFwSelector.TrySelect("NT51932", false, version,
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));

        Assert.Null(issue);
        Assert.NotNull(selection!.PostbuildProfile);
        Assert.NotNull(selection.TpFlashMap);
    }

    /// <summary>ICs with admitted 1.x evidence keep version selection and display behavior.</summary>
    [Theory]
    [InlineData("NT51923", "1.0.0")]
    [InlineData("NT51923", "1.4.1")]
    [InlineData("NT51926", "1.0.0")]
    [InlineData("NT51926", "1.4.1")]
    [InlineData("NT51927", "1.0.0")]
    [InlineData("NT51927", "1.4.1")]
    [InlineData("NT51928", "1.0.0")]
    [InlineData("NT51928", "1.4.1")]
    public void ExistingCommon1xIcsRemainSelectable(string icId, string version)
    {
        Assert.True(BuiltInCommonFwSelector.TrySelect(icId, true, version,
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));

        Assert.Null(issue);
        Assert.NotNull(selection!.PostbuildProfile);
        Assert.Same(selection.TpFlashMap, BuiltInCommonFwSelector.FindTpFlashMap(icId, version));
    }
}
