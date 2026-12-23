using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Runtime cause bindings preserve blocker facts, priority and fallback messages.</summary>
public sealed class TypedRuntimeCauseMessageTests
{
    /// <summary>Only the unavailable typed cause replaces the runtime blocker sentence.</summary>
    [Theory]
    [InlineData(false, ExternalProcessorEnvironmentIssueCodes.EnvironmentUnavailable, "External tools are unavailable.\nSelect Refresh under System activity in Message Center.")]
    [InlineData(true, ExternalProcessorEnvironmentIssueCodes.EnvironmentUnavailable, "外部工具目前無法使用。\n請在訊息中心的「系統活動」按「重新整理」。")]
    [InlineData(false, null, "A required external tool is not ready.\nSelect Refresh under System activity in Message Center.")]
    [InlineData(true, null, "必要的外部工具尚未就緒。\n請在訊息中心的「系統活動」按「重新整理」。")]
    [InlineData(false, "external-environment.discovery-failed", "A required external tool is not ready.\nSelect Refresh under System activity in Message Center.")]
    [InlineData(true, "external-environment.discovery-failed", "必要的外部工具尚未就緒。\n請在訊息中心的「系統活動」按「重新整理」。")]
    [InlineData(false, "future-cause", "A required external tool is not ready.\nSelect Refresh under System activity in Message Center.")]
    [InlineData(true, "future-cause", "必要的外部工具尚未就緒。\n請在訊息中心的「系統活動」按「重新整理」。")]
    public void RuntimeCauseSelectsSentenceAndPreservesBlockers(bool chinese, string? cause, string expected)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        CapabilityActionBlocker blocker = new(CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked,
            CapabilityReadinessDimension.RuntimeDependency, "processor:tool", "Opaque detail external-environment.unavailable",
            CapabilityReadinessNextAction.RefreshRuntimeDependencies)
        {
            RuntimeDependencyIssueCode = cause,
        };
        CapabilityActionBlocker second = blocker with
        {
            SubjectId = "second:tool",
            Message = "Second original detail",
        };
        CapabilityActionAvailability availability = new([new RankedBlocker(BlockerRank.Execution, second), new RankedBlocker(BlockerRank.Authoring, blocker)]);

        IssueCardViewModel card = IssueCardViewModel.FromBuildAvailability(availability, [], text, false, string.Empty);

        Assert.Equal(expected, text.FormatCapabilityActionBlocker(blocker));
        // The English card keeps the producer reason before the next step; the Chinese card has no reason.
        ArgumentNullException.ThrowIfNull(expected);
        string[] lines = expected.Split('\n');
        Assert.Equal(chinese ? expected : lines[0], card.Summary);
        Assert.Equal(chinese ? string.Empty : blocker.Message + Environment.NewLine + lines[1], card.Action);
        Assert.Equal(!chinese, card.VisibleText.Contains(blocker.Message, StringComparison.Ordinal));
        Assert.DoesNotContain(blocker.SubjectId, card.AutomationText, StringComparison.Ordinal);
        Assert.DoesNotContain(second.SubjectId, card.AutomationText, StringComparison.Ordinal);
        Assert.Equal(blocker.Code, card.DiagnosticCode);
        Assert.True(card.IsError);
        Assert.False(availability.IsAvailable);
        Assert.Same(blocker, availability.PrimaryBlocker);
        Assert.Collection(availability.Blockers,
            first =>
            {
                Assert.Same(blocker, first);
            },
            next =>
            {
                Assert.Same(second, next);
            });
        Assert.Equal(1, card.AdditionalBlockerCount);
        Assert.Equal(text.FormatAdditionalBuildBlockers(1,
            chinese ? expected : expected + Environment.NewLine + second.Message), card.AdditionalBlockerText);
        Assert.Equal(CapabilityReadinessNextAction.RefreshRuntimeDependencies, blocker.NextAction);
    }

    /// <summary>The same cause on a different blocker code leaves its existing sentence unchanged.</summary>
    [Theory]
    [InlineData(false, "External tool status is not current.\nSelect Refresh under System activity in Message Center.")]
    [InlineData(true, "外部工具狀態尚未更新。\n請在訊息中心的「系統活動」按「重新整理」。")]
    public void UnavailableCauseDoesNotReplaceStaleSnapshotSentence(bool chinese, string expected)
    {
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        CapabilityActionBlocker blocker = new(CapabilityActionReadinessIssueCodes.RuntimeSnapshotStale,
            CapabilityReadinessDimension.RuntimeDependency, "route", "Original stale detail",
            CapabilityReadinessNextAction.RefreshRuntimeDependencies)
        {
            RuntimeDependencyIssueCode = ExternalProcessorEnvironmentIssueCodes.EnvironmentUnavailable,
        };

        Assert.Equal(expected, text.FormatCapabilityActionBlocker(blocker));
    }
}
