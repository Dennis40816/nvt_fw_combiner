// Resource bags intentionally expose many concise bindable labels; XML comments on each label add noise.
#pragma warning disable CS1591

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string MessageCenterTitle { get; private init; } = string.Empty;

    public string MessageCenterTooltip { get; private init; } = string.Empty;

    public string RunReportsLabel { get; private init; } = string.Empty;

    public string SystemInformationLabel { get; private init; } = string.Empty;

    public string RefreshDiagnosticsLabel { get; private init; } = string.Empty;

    public string NoActiveDiagnosticsLabel { get; private init; } = string.Empty;

    public string OpenReportHistoryLabel { get; private init; } = string.Empty;

    public string DiagnosticsExportedLabel { get; private init; } = string.Empty;

    public string DiagnosticsExportFailedLabel { get; private init; } = string.Empty;

    public string RefreshingDiagnosticsLabel { get; private init; } = string.Empty;

    public string SystemActivityTitle { get; private init; } = string.Empty;

    public string SystemActivitySubtitle { get; private init; } = string.Empty;

    public string ImportantActivityLabel { get; private init; } = string.Empty;

    public string WarningActivityLabel { get; private init; } = string.Empty;

    public string ErrorActivityLabel { get; private init; } = string.Empty;

    public string ShowDebugActivityLabel { get; private init; } = string.Empty;

    public string HideDebugActivityLabel { get; private init; } = string.Empty;

    public string SessionActivityNotice { get; private init; } = string.Empty;

    public string NoActivityLabel { get; private init; } = string.Empty;

    public string ExportActivityLabel { get; private init; } = string.Empty;

    public string FormatMessageCenterAccessibleName(int activeCount)
    {
        return activeCount == 0
            ? MessageCenterTitle
            : SelectLanguage(
                $"{MessageCenterTitle}, {activeCount} active diagnostics",
                $"{MessageCenterTitle}，{activeCount} 個目前診斷");
    }

    public string FormatSystemDiagnosticAnnouncement(int activeCount)
    {
        return activeCount == 0
            ? NoActiveDiagnosticsLabel
            : SelectLanguage(
                $"{activeCount} active system diagnostics.",
                $"目前有 {activeCount} 個系統診斷。");
    }

    public string GetCatalogStateLabel(CanonicalSupportMatrixCatalogState state)
    {
        return state switch
        {
            CanonicalSupportMatrixCatalogState.Loading =>
                SelectLanguage("Loading", "載入中"),
            CanonicalSupportMatrixCatalogState.Current =>
                SelectLanguage("Current", "目前版本"),
            CanonicalSupportMatrixCatalogState.LastKnownGood =>
                SelectLanguage("Last-known-good", "最後已知正常版本"),
            CanonicalSupportMatrixCatalogState.ColdStartBlocked =>
                SelectLanguage("Unavailable", "無法使用"),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
        };
    }

    public string FormatExternalEnvironmentSummary(ExternalProcessorEnvironmentStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        string state = status.State switch
        {
            ExternalProcessorEnvironmentState.NotLoaded => SelectLanguage("Not loaded", "尚未載入"),
            ExternalProcessorEnvironmentState.Loading => SelectLanguage("Loading", "載入中"),
            ExternalProcessorEnvironmentState.Current => SelectLanguage("Current", "目前版本"),
            ExternalProcessorEnvironmentState.LastKnownGood =>
                SelectLanguage("Last-known-good", "最後已知正常版本"),
            ExternalProcessorEnvironmentState.Unavailable => SelectLanguage("Unavailable", "無法使用"),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status.State, null),
        };
        return SelectLanguage(
            $"{state} · {status.ManifestCount} manifests · generation {status.PublicationGeneration}",
            $"{state} · {status.ManifestCount} 個 manifest · 第 {status.PublicationGeneration} 代");
    }

    public string GetSystemDiagnosticCategory(SystemDiagnosticCategory category)
    {
        return category switch
        {
            SystemDiagnosticCategory.CapabilityCatalog =>
                SelectLanguage("Capability catalog", "Capability 目錄"),
            SystemDiagnosticCategory.ExternalProcessorEnvironment =>
                SelectLanguage("External tools", "外部工具"),
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
        };
    }

    public string GetSystemDiagnosticMessage(ActionableSystemDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return diagnostic.Code switch
        {
            SystemDiagnosticCodes.CapabilityCatalogUnavailable => SelectLanguage(
                "The capability catalog is unavailable, blocking Build; select Refresh under System activity in Message Center.",
                "功能目錄無法使用而阻擋 Build，請在訊息中心的「系統活動」按「重新整理」。"),
            SystemDiagnosticCodes.PrebuiltCatalogUnused => SelectLanguage(diagnostic.Message, "未使用預建 Profile 目錄；目前使用 JSON admission。"),
            SystemDiagnosticCodes.CapabilityCatalogLastKnownGood => SelectLanguage(diagnostic.Message, "Capability 目錄重新載入失敗；目前仍使用最後已知正常版本。"),
            SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable => SelectLanguage(diagnostic.Message, "外部工具環境無法使用。"),
            SystemDiagnosticCodes.ExternalProcessorEnvironmentLastKnownGood => SelectLanguage(diagnostic.Message, "外部工具重新整理失敗；目前仍使用最後已知正常環境。"),
            _ => diagnostic.Message,
        };
    }

    public string GetSystemDiagnosticAction(ActionableSystemDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return diagnostic.Code switch
        {
            SystemDiagnosticCodes.CapabilityCatalogUnavailable => string.Empty,
            SystemDiagnosticCodes.PrebuiltCatalogUnused => SelectLanguage(diagnostic.Action, "請修復或重新安裝套件，然後重新啟動應用程式。"),
            SystemDiagnosticCodes.CapabilityCatalogLastKnownGood => SelectLanguage(diagnostic.Action, "請檢查目錄來源後重新載入。"),
            SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable or
            SystemDiagnosticCodes.ExternalProcessorEnvironmentLastKnownGood => SelectLanguage(diagnostic.Action, "請檢查外部工具 manifest 後重新整理。"),
            _ => diagnostic.Action,
        };
    }
}

#pragma warning restore CS1591
