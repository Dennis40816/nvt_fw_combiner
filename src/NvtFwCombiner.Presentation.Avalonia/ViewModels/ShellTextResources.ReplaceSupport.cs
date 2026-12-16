namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string ReplaceCtrlRamGroupTitle => Get(nameof(ReplaceCtrlRamGroupTitle));
    public string ReplaceLayoutSlotUnavailable => Get(nameof(ReplaceLayoutSlotUnavailable));

    public string GetReplaceNotSupportedStatus(string icId)
    {
        return Get("ReplaceNotSupportedStatus") + Environment.NewLine + icId;
    }
}
