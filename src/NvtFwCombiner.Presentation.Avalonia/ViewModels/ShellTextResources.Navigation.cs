namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string ExitTitle => Get(nameof(ExitTitle));
    public string ExitDetail => Get(nameof(ExitDetail));
    internal string ExitSettingsDetail => Get(nameof(ExitSettingsDetail));
    public string ExitConfirmLabel => Get(nameof(ExitConfirmLabel));
    public string LeaveEditorTitle => Get(nameof(LeaveEditorTitle));
    public string LeaveEditorDetail => Get(nameof(LeaveEditorDetail));
    public string LeaveEditorConfirmLabel => Get("ContinueLabel");
}
