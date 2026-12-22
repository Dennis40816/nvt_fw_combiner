using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Says why one input waits for another; the fact names match the labels on the input cards.</summary>
internal static class PrerequisiteReasonText
{
    /// <summary>Returns the waiting label and detail for a typed selection reason, or null when none is named.</summary>
    internal static (string Label, string Detail)? ForSelection(
        ShellTextResources text, InputSelectionPrerequisiteReason reason, string inputLabel)
    {
        return reason == InputSelectionPrerequisiteReason.CommonFirmwareVersion
            ? Waiting(text, inputLabel, "Common FW Version",
                text.Format("PrerequisiteCommonFwVersion", inputLabel))
            : null;
    }

    /// <summary>Returns the waiting label and detail for a metadata field read from another input, or null for other fields.</summary>
    internal static (string Label, string Detail)? ForDpVersionField(ShellTextResources text, string? fieldId, string inputLabel)
    {
        return fieldId == FirmwareConfigGeneralParametersFacts.ObservedIcCountFieldId
            ? Waiting(text, inputLabel, "IC Count",
                text.Format("PrerequisiteDpVersion", inputLabel))
            : null;
    }

    private static (string Label, string Detail) Waiting(ShellTextResources text, string inputLabel, string fact, string detail)
    {
        return (text.Format("PrerequisiteWaiting", inputLabel, fact), detail);
    }
}
