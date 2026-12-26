using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Original blocked facts remain renderable across the slot and pending memory surfaces.</summary>
public sealed class MemoryPendingDisplayTests
{
    /// <summary>Blocked layouts name the selected file and keep producer details off screen.</summary>
    [Theory]
    [InlineData(MemoryInputAvailabilityIssue.InspectionFailed, false, "FirmwareInspectionFailedTitle", "MemoryReselectInput")]
    [InlineData(MemoryInputAvailabilityIssue.None, true, "MemoryInputNeedsAttention", "MergeIssueInputErrorAction")]
    [InlineData(MemoryInputAvailabilityIssue.None, false, "MemoryReviewInput", "MemoryReselectInput")]
    public void BlockedLayoutNamesTheSelectedFile(MemoryInputAvailabilityIssue availability, bool refused,
        string titleKey, string actionKey)
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.ChineseTraditional);
        FirmwareSlotViewModel slot = new("dp", "DP BIN", "DP input", FirmwareSlotKind.Dp) { FilePath = "input/panel.bin" };
        MemoryLayoutPendingDisplay pending = new("dp", MemoryArtifactKind.Dp, MemoryPendingPrerequisite.DpBin,
            MemoryLayoutReadiness.Blocked, MemoryLayoutNextAction.ReviewInputIssue, MemoryDiagnosticSeverity.Error,
            AvailabilityIssue: availability, AuthoringIssues: refused ? [new CompositionIssue("code", "Raw detail")] : []);

        (string label, string detail) = text.GetBlockingInputText(pending, slot);

        Assert.Equal(text.Format(titleKey, "DP BIN"), label);
        Assert.Equal(text.FileFact("panel.bin") + Environment.NewLine + text.Get(actionKey), detail);
    }

    /// <summary>Non-terminal prerequisite errors use readiness text, not terminal BIN-health formatting.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NonTerminalBlockerKeepsErrorCardAndPendingDetail(bool chinese)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        var slot = new FirmwareSlotViewModel("dp", "DP BIN", "DP input", FirmwareSlotKind.Dp, addressSpaceId: "dp-input") { FilePath = "dp.bin" };
        var status = new AuthoringInputSlotStatus(
            new CapabilityRouteIdentity("NT-SYNTHETIC", ExperienceIds.StandardMerge, "none", "default"),
            new ResolutionToken("pending-test"), new AuthoringRevision(1), new string('a', 64), null,
            new InputSelectionMemberReadiness("dp-input", true, ResolvedChildReadiness.Blocked, false, "Unresolved prerequisite", null),
            "dp-input", null, null, null, "dp.bin");
        slot.ApplyExperienceText(text);
        FirmwareInspectionProjection.ApplyInputSlotInspection(slot, status, text);
        Assert.Same(status, slot.InputIssueStatus);
        Assert.True(Assert.IsType<IssueCardViewModel>(slot.IssueCard).IsError);
        (_, _, IReadOnlyList<MemoryCoverageSegmentViewModel> coverage) = UiCompositionRunner.GetPendingMemoryDisplay(
            text, [slot], MemoryPendingPrerequisite.DpBin);
        Assert.Equal(text.GetDpInputSelectionReadinessDetail(status.SelectionReadiness), Assert.Single(coverage).Detail);
        slot.FilePath = "different.bin";
        Assert.Null(slot.InputIssueStatus);
        Assert.Empty(slot.InputAuthoringIssues);
        Assert.Equal(MemoryInputAvailabilityIssue.None, slot.InputAvailabilityIssue);
    }
}
