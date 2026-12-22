using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Diagnostic history uses recorded causes and preserves severity and technical context.</summary>
public sealed class TypedDiagnosticCauseMessageTests
{
    /// <summary>Each known issue has bilingual activation and resolution history independent of current diagnostics.</summary>
    [Theory]
    [InlineData(SystemDiagnosticCodes.CapabilityCatalogUnavailable,
        "The catalog was unavailable and blocked Build.", "當時目錄無法使用而阻擋 Build。",
        "The catalog loading issue", "目錄載入問題")]
    [InlineData(SystemDiagnosticCodes.CapabilityCatalogLastKnownGood,
        "Catalog refresh failed.", "當時目錄重新整理失敗。",
        "The catalog refresh warning", "目錄重新整理警告")]
    [InlineData(SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable,
        "External tools were unavailable.", "當時外部工具無法使用。",
        "The external tool availability warning", "外部工具可用性警告")]
    [InlineData(SystemDiagnosticCodes.ExternalProcessorEnvironmentLastKnownGood,
        "External tool refresh failed.", "當時外部工具重新整理失敗。",
        "The external tool refresh warning", "外部工具重新整理警告")]
    [InlineData(SystemDiagnosticCodes.PrebuiltCatalogUnused,
        "The prebuilt catalog was unused.", "當時未使用預建目錄。",
        "The prebuilt catalog warning", "預建目錄警告")]
    public void RecordedDiagnosticHistoryRetranslatesWithoutLosingItsCause(
        string code, string activatedEnglish, string activatedChinese, string issueEnglish, string issueChinese)
    {
        ActionableSystemDiagnostic diagnostic = new(code, SystemDiagnosticCategory.CapabilityCatalog,
            SystemDiagnosticSeverity.Warning, "Recorded cause.", "Recorded corrective action.");
        SystemActivityEntry activated = new(1, DateTimeOffset.UnixEpoch,
            new SystemActivityDraft(SystemActivityCodes.DiagnosticActivated, SystemActivityImportance.Important,
                SystemActivityCategory.Diagnostics, SystemActivitySeverity.Warning, code)
            {
                Diagnostic = diagnostic,
            });
        SystemActivityEntry resolved = new(2, DateTimeOffset.UnixEpoch,
            new SystemActivityDraft(SystemActivityCodes.DiagnosticResolved, SystemActivityImportance.Important,
                SystemActivityCategory.Diagnostics, SystemActivitySeverity.Success, code)
            {
                Diagnostic = diagnostic,
            });

        foreach (ShellLanguage language in new[]
                 { ShellLanguage.English, ShellLanguage.ChineseTraditional, ShellLanguage.English })
        {
            ShellTextResources text = ShellTextResources.For(language);
            bool chinese = language == ShellLanguage.ChineseTraditional;
            // Old titles are generic and details omit the recorded message/action in both languages.
            Assert.Equal(chinese ? activatedChinese + "\n請按「重新整理」確認目前狀態。"
                : activatedEnglish + "\nSelect Refresh to check the current status.", text.GetSystemActivityTitle(activated));
            Assert.Equal(chinese ? issueChinese + "已解除。\n請按「重新整理」確認目前狀態。"
                : issueEnglish + " is no longer active.\nSelect Refresh to check the current status.", text.GetSystemActivityTitle(resolved));
            Assert.Equal(code + " · Recorded cause. · Recorded corrective action.", text.GetSystemActivityDetail(activated));
            Assert.Equal(code + " · Recorded cause. · Recorded corrective action.", text.GetSystemActivityDetail(resolved));
            // These preservation and button-label guards already pass before the change.
            Assert.Equal(chinese ? "重新整理" : "Refresh", text.RefreshDiagnosticsLabel);
            Assert.Same(diagnostic, activated.Diagnostic);
            Assert.Same(diagnostic, resolved.Diagnostic);
        }
    }

    /// <summary>Unknown issues retain their recorded message and action for activation and resolution.</summary>
    [Theory]
    [InlineData(false, SystemDiagnosticNextAction.None)]
    [InlineData(true, SystemDiagnosticNextAction.None)]
    [InlineData(false, SystemDiagnosticNextAction.ReviewCatalogAndReload)]
    [InlineData(true, SystemDiagnosticNextAction.ReviewCatalogAndReload)]
    [InlineData(false, SystemDiagnosticNextAction.ReviewExternalToolsAndRefresh)]
    [InlineData(true, SystemDiagnosticNextAction.ReviewExternalToolsAndRefresh)]
    [InlineData(false, SystemDiagnosticNextAction.RepairPackageAndRestart)]
    [InlineData(true, SystemDiagnosticNextAction.RepairPackageAndRestart)]
    public void UnknownDiagnosticPreservesOriginalTextAndContext(bool chinese, SystemDiagnosticNextAction nextAction)
    {
        ActionableSystemDiagnostic diagnostic = new("opaque-diagnostic-code", SystemDiagnosticCategory.CapabilityCatalog,
            SystemDiagnosticSeverity.Blocking, "Original diagnostic message", "Original corrective detail")
        {
            NextAction = nextAction,
        };
        foreach (string code in new[] { SystemActivityCodes.DiagnosticActivated, SystemActivityCodes.DiagnosticResolved })
        {
            SystemActivityEntry activity = new(1, DateTimeOffset.UnixEpoch,
                new SystemActivityDraft(code, SystemActivityImportance.Important,
                    SystemActivityCategory.Diagnostics, SystemActivitySeverity.Warning, diagnostic.Code, "original-context")
                {
                    Diagnostic = diagnostic,
                });
            ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);

            // Generic old titles and token-only details lose the original cause and remedy.
            Assert.Equal("Original diagnostic message Original corrective detail", text.GetSystemActivityTitle(activity));
            Assert.Equal("opaque-diagnostic-code · original-context · Original diagnostic message · Original corrective detail",
                text.GetSystemActivityDetail(activity));
            // Existing typed metadata and severity must remain unchanged.
            Assert.Equal(SystemActivitySeverity.Warning, activity.Severity);
            Assert.Equal(SystemActivityImportance.Important, activity.Importance);
            Assert.Equal(SystemActivityCategory.Diagnostics, activity.Category);
            Assert.Same(diagnostic, activity.Diagnostic);
            Assert.Equal(nextAction, diagnostic.NextAction);
        }
    }

    /// <summary>Records without a diagnostic retain their existing bilingual fallback and context.</summary>
    [Theory]
    [InlineData(false, SystemActivityCodes.DiagnosticActivated, "System issue found")]
    [InlineData(true, SystemActivityCodes.DiagnosticActivated, "發現系統問題")]
    [InlineData(false, SystemActivityCodes.DiagnosticResolved, "System issue resolved")]
    [InlineData(true, SystemActivityCodes.DiagnosticResolved, "系統問題已解除")]
    public void UnboundActivityKeepsExistingTitle(bool chinese, string code, string expected)
    {
        SystemActivityEntry activity = new(1, DateTimeOffset.UnixEpoch,
            new SystemActivityDraft(code, SystemActivityImportance.Important, SystemActivityCategory.Diagnostics,
                SystemActivitySeverity.Warning, "A system issue was detected", "Refresh"));
        ShellTextResources text = ShellTextResources.For(chinese ? ShellLanguage.ChineseTraditional : ShellLanguage.English);

        // These compatibility guards already pass; missing historical snapshots must remain readable.
        Assert.Equal(expected, text.GetSystemActivityTitle(activity));
        Assert.Equal("A system issue was detected · Refresh", text.GetSystemActivityDetail(activity));
        Assert.Equal(SystemActivitySeverity.Warning, activity.Severity);
    }
}
