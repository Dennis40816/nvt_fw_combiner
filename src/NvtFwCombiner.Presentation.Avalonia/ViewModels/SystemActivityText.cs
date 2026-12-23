using System.Globalization;
using NvtFwCombiner.Application.Diagnostics;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localizes stable Application activity entries without owning history state.</summary>
internal static class SystemActivityText
{
    internal static string FormatSessionActivitySummary(this ShellTextResources text, int count)
    {
        return text.Format("SessionActivitySummary", count);
    }

    internal static string GetSystemActivityCategory(
        this ShellTextResources text,
        SystemActivityCategory category)
    {
        return category switch
        {
            SystemActivityCategory.Session => text.Get("SystemActivityCategorySession"),
            SystemActivityCategory.Diagnostics => text.Get("SystemActivityCategoryDiagnostics"),
            SystemActivityCategory.Navigation => text.Get("SystemActivityCategoryNavigation"),
            SystemActivityCategory.Workflow => text.Get("SystemActivityCategoryWorkflow"),
            SystemActivityCategory.Input => text.Get("InputWord"),
            SystemActivityCategory.Composition => text.Get("SystemActivityCategoryComposition"),
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
        };
    }

    internal static string GetSystemActivityStatus(
        this ShellTextResources text,
        SystemActivitySeverity severity)
    {
        return severity switch
        {
            SystemActivitySeverity.Information => text.Get("InfoLabel"),
            SystemActivitySeverity.Success => text.Get("SystemActivitySeveritySuccess"),
            SystemActivitySeverity.Warning => text.Get("WarningLabel"),
            SystemActivitySeverity.Error => text.Get("ErrorLabel"),
            _ => throw new ArgumentOutOfRangeException(nameof(severity), severity, null),
        };
    }

    internal static string GetSystemActivityTitle(
        this ShellTextResources text,
        SystemActivityEntry activity,
        bool showDebug = true)
    {
        ArgumentNullException.ThrowIfNull(activity);
        return activity.Code switch
        {
            SystemActivityCodes.ApplicationStarted => text.Get("ActivityApplicationStarted"),
            SystemActivityCodes.StartupReady => text.Get("ActivityStartupReady"),
            SystemActivityCodes.DiagnosticActivated or SystemActivityCodes.DiagnosticResolved
                when activity.Diagnostic is { } diagnostic => GetDiagnosticHistoryTitle(
                    text, diagnostic, activity.Code == SystemActivityCodes.DiagnosticResolved),
            SystemActivityCodes.DiagnosticActivated => text.Get("ActivityDiagnosticActivated"),
            SystemActivityCodes.DiagnosticResolved => text.Get("ActivityDiagnosticResolved"),
            SystemActivityCodes.SystemRefreshed => text.Get("ActivitySystemRefreshed"),
            SystemActivityCodes.UserNavigated => text.Get("ActivityUserNavigated"),
            SystemActivityCodes.SettingsOpened => text.Get("ActivitySettingsOpened"),
            SystemActivityCodes.ModeSelected => text.Get("ActivityModeSelected"),
            SystemActivityCodes.IcSelected => text.Get("ActivityIcSelected"),
            SystemActivityCodes.NumberSelected => text.Get("ActivityNumberSelected"),
            SystemActivityCodes.InputSelected => text.Get("ActivityInputSelected"),
            SystemActivityCodes.PreviewStarted => text.Get("ActivityPreviewStarted"),
            SystemActivityCodes.BuildStarted => text.Get("ActivityBuildStarted"),
            SystemActivityCodes.PreviewCompleted => text.Get("ActivityPreviewCompleted"),
            SystemActivityCodes.BuildCompleted => text.Get("ActivityBuildCompleted"),
            SystemActivityCodes.PreviewFailed => text.Get("ActivityPreviewFailed"),
            SystemActivityCodes.BuildFailed => text.Get("ActivityBuildFailed"),
            SystemActivityCodes.DiagnosticsRefreshRequested => text.Get("ActivityDiagnosticsRefreshRequested"),
            SystemActivityCodes.DiagnosticsExported => text.Get("ActivityDiagnosticsExported"),
            SystemActivityCodes.DiagnosticsExportFailed => text.DiagnosticsExportFailedLabel,
            SystemActivityCodes.UiEventFailed => text.Get("UiEventFailedTitle"),
            _ => showDebug ? activity.Code : string.Empty,
        };
    }

    internal static string GetSystemActivityDetail(
        this ShellTextResources text,
        SystemActivityEntry activity)
    {
        ArgumentNullException.ThrowIfNull(activity);
        if (activity.Code == SystemActivityCodes.StartupReady &&
            long.TryParse(activity.SubjectId, NumberStyles.None, CultureInfo.InvariantCulture, out long milliseconds))
        {
            string duration = milliseconds.ToString("N0", CultureInfo.InvariantCulture);
            return text.Format("SystemActivityDetail", duration);
        }

        string tokens = string.Join(" · ", new[]
        {
            activity.SubjectId, activity.ContextId, activity.Diagnostic?.Message, activity.Diagnostic?.Action,
        }.Where(static value => !string.IsNullOrWhiteSpace(value)));
        return tokens;
    }

    private static string GetDiagnosticHistoryTitle(
        ShellTextResources text,
        ActionableSystemDiagnostic diagnostic,
        bool resolved)
    {
        string? summary = diagnostic.Code switch
        {
            SystemDiagnosticCodes.CapabilityCatalogUnavailable => resolved
                ? text.Get("HistoryCapabilityCatalogUnavailableResolved")
                : text.Get("HistoryCapabilityCatalogUnavailableActive"),
            SystemDiagnosticCodes.CapabilityCatalogLastKnownGood => resolved
                ? text.Get("HistoryCapabilityCatalogLastKnownGoodResolved")
                : text.Get("HistoryCapabilityCatalogLastKnownGoodActive"),
            SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable => resolved
                ? text.Get("HistoryExternalProcessorEnvironmentUnavailableResolved")
                : text.Get("HistoryExternalProcessorEnvironmentUnavailableActive"),
            SystemDiagnosticCodes.ExternalProcessorEnvironmentLastKnownGood => resolved
                ? text.Get("HistoryExternalProcessorEnvironmentLastKnownGoodResolved")
                : text.Get("HistoryExternalProcessorEnvironmentLastKnownGoodActive"),
            SystemDiagnosticCodes.PrebuiltCatalogUnused => resolved
                ? text.Get("HistoryPrebuiltCatalogUnusedResolved")
                : text.Get("HistoryPrebuiltCatalogUnusedActive"),
            _ => null,
        };
        return summary is null
            ? $"{diagnostic.Message} {diagnostic.Action}".TrimEnd()
            : summary + "\n" + text.Get("ActivityRefreshHint").Trim();
    }
}
