namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localized selected-file reminders using the active shell language.</summary>
internal static class FirmwareSelectionText
{
    internal static string SelectedFilesChangedTitle(this ShellTextResources text)
    {
        return text.SelectLanguage("Input files changed", "輸入檔案已變更");
    }

    internal static string FormatSelectedFilesChanged(this ShellTextResources text, string fileNames)
    {
        return text.SelectLanguage(
            $"Select these files again: {fileNames}",
            $"請重新選取這些檔案：{fileNames}");
    }

    internal static string FormatFirmwareSelectionNotRetainedToast(this ShellTextResources text, string fileName)
    {
        return text.SelectLanguage(
            "The previous BIN selection was not kept for this IC; select a compatible BIN.",
            "切換至此 IC 後未保留先前的 BIN 選擇，請選擇相容的 BIN。") + Environment.NewLine + fileName;
    }
}
