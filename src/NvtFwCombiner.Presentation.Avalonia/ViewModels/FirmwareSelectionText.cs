namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localized selected-file reminders using the active shell language.</summary>
internal static class FirmwareSelectionText
{
    internal static string SelectedFilesChangedTitle(this ShellTextResources text)
    {
        return text.Get("SelectedFilesChangedTitle");
    }

    internal static string FormatSelectedFilesChanged(this ShellTextResources text, string fileNames)
    {
        return text.Format("SelectedFilesChanged", fileNames);
    }

    internal static string FormatFirmwareSelectionNotRetainedToast(this ShellTextResources text, string fileName)
    {
        return text.Get("FirmwareSelectionNotRetainedToast") + Environment.NewLine + fileName;
    }
}
