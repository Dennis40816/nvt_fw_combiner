namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string ReplaceCtrlRamGroupTitle => Get(nameof(ReplaceCtrlRamGroupTitle));
    public string ReplaceLayoutSlotUnavailable => Get(nameof(ReplaceLayoutSlotUnavailable));

    public string GetReplaceNotSupportedStatus(string icId, string mode)
    {
        return Format("ReplaceNotSupportedStatus", icId, WorkflowModeDisplayConverters.GetDisplayName(mode));
    }

    internal ReportLineViewModel FormatReplaceSelectionRow(string key, string value = "")
    {
        string[] lines = Format(key, value).Split('\n');
        return new ReportLineViewModel(lines[0], lines[1], lines[2]);
    }
}
