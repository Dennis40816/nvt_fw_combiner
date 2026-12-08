// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Composition;

namespace NvtFwCombiner.Infrastructure.Tests.Composition;

/// <summary>Common FW minimum regression coverage through existing owners.</summary>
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
        ArgumentNullException.ThrowIfNull(icId);

        Assert.False(BuiltInCommonFwSelector.TrySelectCtrlRam(icId, true, "1.255.255",
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));

        Assert.Null(selection);
        Assert.NotNull(issue);
        Assert.Equal(CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnsupported, issue.Code);
        Assert.Equal($"{icId} Common FW 1.255.255 is below the minimum supported version 2.0.0.", issue.Message);
        Assert.Equal("postbuild", issue.OperationId);
        Assert.Null(BuiltInCommonFwSelector.FindCtrlRamTpFlashMap(icId, "1.255.255", out string? displayIssue));
        Assert.Equal(issue.Message, displayIssue);
    }

    /// <summary>Boundary and patch versions retain the original profile and map.</summary>
    [Theory]
    [InlineData("NT51919", "2.0.0")]
    [InlineData("NT51929", "2.0.0")]
    [InlineData("NT51932", "2.0.0")]
    [InlineData("NT51950", "2.0.0")]
    [InlineData("NT51951", "2.0.0")]
    [InlineData("NT51932", "2.0.1")]
    public void AtAndAboveMinimumSelectsTheOriginalMap(string icId, string version)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(version);

        Assert.True(BuiltInCommonFwSelector.TrySelectCtrlRam(icId, true, version,
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));

        Assert.Null(issue);
        Assert.NotNull(selection!.PostbuildProfile);
        Assert.True(BuiltInTpFlashMapCatalog.TryFind(icId, out TpFlashMapProfile? map));
        Assert.Same(map, selection.TpFlashMap);
    }

    /// <summary>Unreadable metadata still selects the sole profile and map.</summary>
    [Theory]
    [InlineData("NT51919", null)]
    [InlineData("NT51929", null)]
    [InlineData("NT51932", null)]
    [InlineData("NT51950", null)]
    [InlineData("NT51951", null)]
    [InlineData("NT51932", "invalid")]
    public void UnreadableVersionDoesNotIntroduceARefusal(string icId, string? version)
    {
        ArgumentNullException.ThrowIfNull(icId);

        Assert.True(BuiltInCommonFwSelector.TrySelectCtrlRam(icId, false, version,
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
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(version);

        Assert.True(BuiltInCommonFwSelector.TrySelectCtrlRam(icId, true, version,
            out BuiltInCommonFwSelection? selection, out CompositionIssue? issue));

        Assert.Null(issue);
        Assert.NotNull(selection!.PostbuildProfile);
        Assert.Same(selection.TpFlashMap, BuiltInCommonFwSelector.FindCtrlRamTpFlashMap(icId, version, out _));
    }
}
