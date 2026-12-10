// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Checks the shared LDC slot wording used by native AB authoring.</summary>
public sealed partial class ShellNavigationSystemTests
{
    /// <summary>AB LDC reuses Standard Merge wording in both languages without inventing size requirements.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AbLdcSlotReusesStandardMergeText(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        CompiledAuthoringInputBinding input = new("ldc-input", "ldc-input", "ldc");

        Assert.Equal("LDC BIN", ShellTextResources.GetAbSlotTitle(input.Role));
        Assert.Equal(text.MergeLdcSlotDescription, text.GetAbSlotDescription(input));
        Assert.Equal(text.MergeLdcSlotDescription, text.GetAbSlotDescription(input with { RequiredEndExclusive = 1 }));
        InputSelectionMemberReadiness optional = new(input.SlotId, false, ResolvedChildReadiness.PendingInput,
            CanSelect: true, Reason: null, NextAction: null, IsRequired: false);
        Assert.Equal(text.OptionalLabel, text.GetDpInputSelectionReadinessLabel(optional));
        _ = Assert.Throws<InvalidOperationException>(() => ShellTextResources.GetAbSlotTitle("unrecognized"));
        _ = Assert.Throws<InvalidOperationException>(() => text.GetAbSlotDescription(input with { Role = "unrecognized" }));
    }
}
