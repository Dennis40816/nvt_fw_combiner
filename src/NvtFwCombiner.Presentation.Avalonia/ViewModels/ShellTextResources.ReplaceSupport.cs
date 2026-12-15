namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string GetReplaceNotSupportedStatus(string icId)
    {
        return Get("ReplaceNotSupportedStatus") + Environment.NewLine + icId;
    }
}
