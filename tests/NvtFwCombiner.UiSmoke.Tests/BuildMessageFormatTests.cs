using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Build guidance uses typed codes and actions without exposing Application English.</summary>
public sealed class BuildMessageFormatTests
{
    /// <summary>Every supported next action remains localized when the blocker code is unknown.</summary>
    [Theory]
    [InlineData(false, CapabilityReadinessNextAction.SelectAvailableRoute, "BuildActionSelectAvailableRoute")]
    [InlineData(true, CapabilityReadinessNextAction.SelectAvailableRoute, "BuildActionSelectAvailableRoute")]
    [InlineData(false, CapabilityReadinessNextAction.LoadRequiredInput, "BuildActionLoadRequiredInput")]
    [InlineData(true, CapabilityReadinessNextAction.LoadRequiredInput, "BuildActionLoadRequiredInput")]
    [InlineData(false, CapabilityReadinessNextAction.CorrectInput, "BuildActionCorrectInput")]
    [InlineData(true, CapabilityReadinessNextAction.CorrectInput, "BuildActionCorrectInput")]
    [InlineData(false, CapabilityReadinessNextAction.ReviewConfiguration, "BuildActionReviewConfiguration")]
    [InlineData(true, CapabilityReadinessNextAction.ReviewConfiguration, "BuildActionReviewConfiguration")]
    [InlineData(false, CapabilityReadinessNextAction.ReviewCompilation, "BuildActionReviewCompilation")]
    [InlineData(true, CapabilityReadinessNextAction.ReviewCompilation, "BuildActionReviewCompilation")]
    [InlineData(false, CapabilityReadinessNextAction.RefreshRuntimeDependencies, "BuildActionRefreshRuntimeDependencies")]
    [InlineData(true, CapabilityReadinessNextAction.RefreshRuntimeDependencies, "BuildActionRefreshRuntimeDependencies")]
    public void UnknownCodeKeepsLocalizedNextAction(bool chinese, CapabilityReadinessNextAction action, string actionKey)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        CapabilityActionBlocker blocker = new("future-blocker", CapabilityReadinessDimension.Input,
            "source", "Opaque Application English", action);
        CapabilityActionAvailability availability = new([new RankedBlocker(0, blocker)]);
        IssueCardViewModel card = IssueCardViewModel.FromBuildAvailability(availability, [], text, false, string.Empty);
        string[] lines = card.VisibleText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

        Assert.Equal(2, lines.Length);
        Assert.Equal(text.Get("BuildBlockerUnknown"), lines[0]);
        Assert.Equal(text.Get(actionKey), lines[1]);
        Assert.Equal(blocker.Code, card.DiagnosticCode);
        Assert.DoesNotContain(blocker.Code, card.VisibleText, StringComparison.Ordinal);
        Assert.DoesNotContain(blocker.Message, card.VisibleText, StringComparison.Ordinal);
        Assert.Empty(card.Action);
        Assert.Same(blocker, availability.PrimaryBlocker);
        Assert.False(availability.IsAvailable);
    }

    /// <summary>Build uses the current selection when no inspected card explains a blocker.</summary>
    [Theory]
    [InlineData(CapabilityActionReadinessIssueCodes.InputBlocked, "BuildBlockerInputBlocked", "DP BIN · panel.bin")]
    [InlineData(CapabilityActionReadinessIssueCodes.InputPending, "BuildBlockerInputPending", "Input: DP BIN")]
    [InlineData(CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted, "BuildBlockerExecutionNotAdmitted", "NT51927 · Standard")]
    [InlineData("unknown", "BuildBlockerUnknown", "NT51927 · Standard")]
    public void BuildAddsOnlyTheRelevantSelection(string code, string key, string fact)
    {
        ShellTextResources text = ShellTextResources.For(ShellLanguage.English);
        FirmwareSlotViewModel slot = new("dp", "DP BIN", "DP input", FirmwareSlotKind.Dp)
        {
            FilePath = code == CapabilityActionReadinessIssueCodes.InputBlocked ? "files/panel.bin" : null,
        };
        CapabilityActionBlocker blocker = new(code, CapabilityReadinessDimension.Input, slot.SlotId,
            "Original detail", CapabilityReadinessNextAction.ReviewCompilation);
        IssueCardViewModel card = IssueCardViewModel.FromBuildAvailability(
            new CapabilityActionAvailability([new RankedBlocker(0, blocker)]), [slot], text, false, string.Empty,
            workflow: "NT51927 · Standard");

        string[] expected = text.Get(key).Split('\n');
        Assert.Equal([expected[0], fact, expected.Length == 1 ? text.Get("BuildActionReviewCompilation") : expected[1]],
            card.VisibleText.ReplaceLineEndings("\n").Split('\n'));
    }

    /// <summary>Refresh and additional-blocker states retain their bilingual meaning and values.</summary>
    [Theory]
    [InlineData(false, "Build is paused while diagnostics refresh.", "1 more blocker: next", "2 more blockers: next")]
    [InlineData(true, "診斷重新整理期間暫停 Build。", "另有 1 個阻擋原因：next", "另有 2 個阻擋原因：next")]
    public void BuildStatesKeepLocalizedMeaning(bool chinese, string paused, string oneMore, string multiple)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        IssueCardViewModel card = IssueCardViewModel.FromBuildAvailability(
            new CapabilityActionAvailability([]), [], text, true, text.Get("BuildPausedDuringRefresh"));

        Assert.Equal(paused, card.Summary);
        Assert.Empty(card.Action);
        Assert.Equal(oneMore, text.FormatAdditionalBuildBlockers(1, "next"));
        Assert.Equal(multiple, text.FormatAdditionalBuildBlockers(2, "next"));
    }
}
