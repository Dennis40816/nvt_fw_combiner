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
                text.SelectLanguage(
                    $"This IC has one map for each Common FW version. Load {inputLabel} so the app can read the Common FW Version in its FWConfig and pick the map.",
                    $"這顆 IC 依 Common FW 版本使用不同的 map。請先載入 {inputLabel}，程式會讀取其中 FWConfig 的 Common FW Version 來選 map。"))
            : null;
    }

    /// <summary>Returns the waiting label and detail for a metadata field read from another input, or null for other fields.</summary>
    internal static (string Label, string Detail)? ForDpVersionField(ShellTextResources text, string? fieldId, string inputLabel)
    {
        return fieldId == FirmwareConfigGeneralParametersFacts.ObservedIcCountFieldId
            ? Waiting(text, inputLabel, "IC Count",
                text.SelectLanguage(
                    $"The DP version sits in a different place for one IC and for cascaded ICs. Load {inputLabel} so the app can read the IC Count in its FWConfig.",
                    $"單顆 IC 與 cascade 的 DP 版本位置不同。請先載入 {inputLabel}，程式會讀取其中 FWConfig 的 IC Count。"))
            : null;
    }

    private static (string Label, string Detail) Waiting(ShellTextResources text, string inputLabel, string fact, string detail)
    {
        return (text.SelectLanguage($"Waiting for {inputLabel}: {fact}", $"等待 {inputLabel}：{fact}"), detail);
    }
}
