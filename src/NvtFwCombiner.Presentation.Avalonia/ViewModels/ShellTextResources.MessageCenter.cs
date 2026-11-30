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
                "Build is blocked: the capability catalog is unavailable. Open Message Center > System activity and select Refresh.",
                "Build 已阻擋：功能目錄無法使用。請開啟「訊息中心 > 系統活動」並按「重新整理」。"),
            SystemDiagnosticCodes.PrebuiltCatalogUnused => SelectLanguage("The prebuilt profile catalog is not in use; profiles are loaded from JSON. Repair or reinstall the package, then restart the app.", "未使用預建 Profile 目錄；目前從 JSON 載入。請修復或重新安裝套件，再重新啟動應用程式。"),
            SystemDiagnosticCodes.CapabilityCatalogLastKnownGood => SelectLanguage("Catalog reload failed. The last known good catalog is still in use. Check the catalog source, then select Refresh.", "目錄重新載入失敗。目前仍使用最後已知正常的目錄。請檢查目錄來源，再按「重新整理」。"),
            SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable => SelectLanguage("External tools are unavailable. Check the tool manifests, then select Refresh.", "外部工具無法使用。請檢查工具 manifest，再按「重新整理」。"),
            SystemDiagnosticCodes.ExternalProcessorEnvironmentLastKnownGood => SelectLanguage("External tool refresh failed. The last known good tools are still in use. Check the tool manifests, then select Refresh.", "外部工具重新整理失敗。目前仍使用最後已知正常的工具。請檢查工具 manifest，再按「重新整理」。"),
            _ => diagnostic.Message,
        };
    }

    public static string GetSystemDiagnosticAction(ActionableSystemDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return diagnostic.Code switch
        {
            SystemDiagnosticCodes.CapabilityCatalogUnavailable or SystemDiagnosticCodes.PrebuiltCatalogUnused or
            SystemDiagnosticCodes.CapabilityCatalogLastKnownGood or SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable or
            SystemDiagnosticCodes.ExternalProcessorEnvironmentLastKnownGood => string.Empty,
            _ => diagnostic.Action,
        };
    }
}

#pragma warning restore CS1591
