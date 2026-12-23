using Avalonia.Controls;
using Avalonia.Interactivity;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

/// <summary>Platform EXE selection for the independent interpreter settings editor.</summary>
public sealed partial class ScriptInterpretersPage : UserControl
{
    /// <summary>Creates the interpreter settings page.</summary>
    public ScriptInterpretersPage()
    {
        InitializeComponent();
    }

    private void Browse_OnClick(object? sender, RoutedEventArgs e)
    {
        UiEvents.Run(this, () => BrowseAsync(sender));
    }

    private async Task BrowseAsync(object? sender)
    {
        if (sender is not Button { Tag: string id } || DataContext is not ScriptInterpretersViewModel vm || !vm.CanEdit)
        {
            return;
        }
        await ScriptSettingsPage.PickFileAsync(this, vm.Text.BrowseInterpreter, new("EXE") { Patterns = ["*.exe"] },
            () => ReferenceEquals(vm, DataContext) && vm.CanEdit, (_, path) =>
            {
                SetPath(vm, id, path);
                return Task.CompletedTask;
            }, vm.ReportUnavailable);
    }

    private void Clear_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string id } && DataContext is ScriptInterpretersViewModel { CanEdit: true } vm)
        {
            SetPath(vm, id, string.Empty);
        }
    }

    private static void SetPath(ScriptInterpretersViewModel vm, string id, string path)
    {
        if (id == "python-main")
        {
            vm.PythonPath = path;
        }
        else if (id == "powershell-main")
        {
            vm.PowerShellPath = path;
        }
    }
}
