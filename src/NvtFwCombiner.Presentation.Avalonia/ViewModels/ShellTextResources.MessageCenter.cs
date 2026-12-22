// Resource bags intentionally expose many concise bindable labels; XML comments on each label add noise.
#pragma warning disable CS1591

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string MessageCenterTitle => Get(nameof(MessageCenterTitle));
    public string MessageCenterTooltip => Get(nameof(MessageCenterTooltip));
    public string RunReportsLabel => Get(nameof(RunReportsLabel));
    public string SystemInformationLabel => Get(nameof(SystemInformationLabel));
    public string RefreshDiagnosticsLabel => Get(nameof(RefreshDiagnosticsLabel));
    public string NoActiveDiagnosticsLabel => Get(nameof(NoActiveDiagnosticsLabel));
    public string DiagnosticsExportedLabel => Get(nameof(DiagnosticsExportedLabel));
    public string DiagnosticsExportFailedLabel => Get(nameof(DiagnosticsExportFailedLabel));
    public string RefreshingDiagnosticsLabel => Get(nameof(RefreshingDiagnosticsLabel));
    public string SystemActivityTitle => Get(nameof(SystemActivityTitle));
    public string SystemActivitySubtitle => Get(nameof(SystemActivitySubtitle));
    public string ImportantActivityLabel => Get(nameof(ImportantActivityLabel));
    public string WarningActivityLabel => Get("WarningsLabel");
    public string ErrorActivityLabel => Get("ErrorsLabel");
    public string ShowDebugActivityLabel => Get(nameof(ShowDebugActivityLabel));

    public string DebugActivitySwitchLabel => Get(nameof(DebugActivitySwitchLabel));
    public string HideDebugActivityLabel => Get(nameof(HideDebugActivityLabel));
    public string NoActivityLabel => Get(nameof(NoActivityLabel));
    public string ExportActivityLabel => Get(nameof(ExportActivityLabel));

    public string FormatMessageCenterAccessibleName(int activeCount)
    {
        return activeCount == 0
            ? MessageCenterTitle
            : Format("MessageCenterAccessibleName", MessageCenterTitle, activeCount);
    }

    public string FormatSystemDiagnosticAnnouncement(int activeCount)
    {
        return activeCount == 0
            ? NoActiveDiagnosticsLabel
            : Format("SystemDiagnosticAnnouncement", activeCount);
    }

    public string GetCatalogStateLabel(CanonicalSupportMatrixCatalogState state)
    {
        return state switch
        {
            CanonicalSupportMatrixCatalogState.Loading => Get("LoadingLabel"),
            CanonicalSupportMatrixCatalogState.Current => Get("CurrentLabel"),
            CanonicalSupportMatrixCatalogState.LastKnownGood => Get("LastKnownGoodLabel"),
            CanonicalSupportMatrixCatalogState.ColdStartBlocked => Get("UnavailableLabel"),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
        };
    }

    public string FormatExternalEnvironmentSummary(ExternalProcessorEnvironmentStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        string state = status.State switch
        {
            ExternalProcessorEnvironmentState.NotLoaded => Get("ExternalToolsNotLoaded"),
            ExternalProcessorEnvironmentState.Loading => Get("LoadingLabel"),
            ExternalProcessorEnvironmentState.Current => Get("CurrentLabel"),
            ExternalProcessorEnvironmentState.LastKnownGood => Get("LastKnownGoodLabel"),
            ExternalProcessorEnvironmentState.Unavailable => Get("UnavailableLabel"),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status.State, null),
        };
        return Format("ExternalEnvironmentSummary", state, status.ManifestCount, status.PublicationGeneration);
    }

    public string GetSystemDiagnosticCategory(SystemDiagnosticCategory category)
    {
        return category switch
        {
            SystemDiagnosticCategory.CapabilityCatalog => Get("SystemDiagnosticCategoryCapabilityCatalog"),
            SystemDiagnosticCategory.ExternalProcessorEnvironment => Get("ExternalToolsLabel"),
            _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
        };
    }

    public string GetSystemDiagnosticMessage(ActionableSystemDiagnostic diagnostic)
    {
        ArgumentNullException.ThrowIfNull(diagnostic);
        return FindSystemDiagnosticMessage(diagnostic) ?? diagnostic.Message;
    }

    /// <summary>Returns localized text for a known system code, or null when only producer text is available.</summary>
    internal string? FindSystemDiagnosticMessage(ActionableSystemDiagnostic diagnostic, bool forBuildStatus = false)
    {
        string suffix = forBuildStatus ? "Build" : string.Empty;
        return diagnostic.Code switch
        {
            SystemDiagnosticCodes.CapabilityCatalogUnavailable => Get("DiagnosticCapabilityCatalogUnavailable" + suffix),
            SystemDiagnosticCodes.PrebuiltCatalogUnused => Get("DiagnosticPrebuiltCatalogUnused" + suffix),
            SystemDiagnosticCodes.CapabilityCatalogLastKnownGood => Get("DiagnosticCapabilityCatalogLastKnownGood" + suffix),
            SystemDiagnosticCodes.ExternalProcessorEnvironmentUnavailable => Get("DiagnosticExternalProcessorEnvironmentUnavailable" + suffix),
            SystemDiagnosticCodes.ExternalProcessorEnvironmentLastKnownGood => Get("DiagnosticExternalProcessorEnvironmentLastKnownGood" + suffix),
            _ => null,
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
