using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Diagnostic activity bindings keep typed actions, severity and existing technical context.</summary>
public sealed class TypedDiagnosticCauseMessageTests
{
    /// <summary>Every supplied diagnostic uses the approved generic sentence without inventing action-specific wording.</summary>
    [Theory]
    [InlineData(false, SystemDiagnosticNextAction.None)]
    [InlineData(true, SystemDiagnosticNextAction.None)]
    [InlineData(false, SystemDiagnosticNextAction.ReviewCatalogAndReload)]
    [InlineData(true, SystemDiagnosticNextAction.ReviewCatalogAndReload)]
    [InlineData(false, SystemDiagnosticNextAction.ReviewExternalToolsAndRefresh)]
    [InlineData(true, SystemDiagnosticNextAction.ReviewExternalToolsAndRefresh)]
    [InlineData(false, SystemDiagnosticNextAction.RepairPackageAndRestart)]
    [InlineData(true, SystemDiagnosticNextAction.RepairPackageAndRestart)]
    public void DiagnosticPresenceSelectsSentenceAndPreservesContext(bool chinese, SystemDiagnosticNextAction nextAction)
    {
        ActionableSystemDiagnostic diagnostic = new("opaque-diagnostic-code", SystemDiagnosticCategory.CapabilityCatalog,
            SystemDiagnosticSeverity.Blocking, "Original diagnostic message", "Original corrective detail")
        {
            NextAction = nextAction,
        };
        SystemActivityEntry activity = new(1, DateTimeOffset.UnixEpoch,
            new SystemActivityDraft(SystemActivityCodes.DiagnosticActivated, SystemActivityImportance.Important,
                SystemActivityCategory.Diagnostics, SystemActivitySeverity.Warning, diagnostic.Code, "original-context")
            {
                Diagnostic = diagnostic,
            });
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);

        Assert.Equal(chinese
            ? "偵測到系統問題，請在「系統活動」按「重新整理」確認目前狀態。"
            : "A system issue was detected; select Refresh in System activity to check the current status.",
            text.GetSystemActivityTitle(activity));
        Assert.Equal("opaque-diagnostic-code · original-context", text.GetSystemActivityDetail(activity));
        Assert.Equal(SystemActivitySeverity.Warning, activity.Severity);
        Assert.Equal(SystemActivityImportance.Important, activity.Importance);
        Assert.Equal(SystemActivityCategory.Diagnostics, activity.Category);
        ActionableSystemDiagnostic captured = Assert.IsType<ActionableSystemDiagnostic>(activity.Diagnostic);
        Assert.Same(diagnostic, captured);
        Assert.Equal(nextAction, captured.NextAction);
        Assert.Equal("Original diagnostic message", captured.Message);
        Assert.Equal("Original corrective detail", captured.Action);
    }

    /// <summary>Missing typed diagnostics and non-activation entries retain their existing bilingual titles.</summary>
    [Theory]
    [InlineData(false, SystemActivityCodes.DiagnosticActivated, false, "System issue detected")]
    [InlineData(true, SystemActivityCodes.DiagnosticActivated, false, "偵測到系統問題")]
    [InlineData(false, SystemActivityCodes.DiagnosticResolved, true, "System issue resolved")]
    [InlineData(true, SystemActivityCodes.DiagnosticResolved, true, "系統問題已解除")]
    public void UnboundActivityKeepsExistingTitle(bool chinese, string code, bool hasDiagnostic, string expected)
    {
        SystemActivityEntry activity = new(1, DateTimeOffset.UnixEpoch,
            new SystemActivityDraft(code, SystemActivityImportance.Important, SystemActivityCategory.Diagnostics,
                SystemActivitySeverity.Warning, "A system issue was detected", "Refresh")
            {
                Diagnostic = hasDiagnostic ? new ActionableSystemDiagnostic("other-code",
                    SystemDiagnosticCategory.CapabilityCatalog, SystemDiagnosticSeverity.Blocking,
                    "Original message", "Original action") : null,
            });
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);

        Assert.Equal(expected, text.GetSystemActivityTitle(activity));
        Assert.Equal("A system issue was detected · Refresh", text.GetSystemActivityDetail(activity));
        Assert.Equal(SystemActivitySeverity.Warning, activity.Severity);
    }
}
