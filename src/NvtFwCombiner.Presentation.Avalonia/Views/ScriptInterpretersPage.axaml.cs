using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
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

    private async void Browse_OnClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string id } || DataContext is not ScriptInterpretersViewModel vm || !vm.CanEdit)
        {
            return;
        }
        IReadOnlyList<IStorageFile> files = [];
        try
        {
            if (TopLevel.GetTopLevel(this)?.StorageProvider is not { CanOpen: true } storage)
            {
                vm.ReportUnavailable();
                return;
            }
            files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = vm.Text.BrowseInterpreter,
                AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("EXE") { Patterns = ["*.exe"] }],
            });
            if (files.Count > 0 && IsEffectivelyVisible && ReferenceEquals(vm, DataContext) && vm.CanEdit)
            {
                if (files[0].TryGetLocalPath() is { } path)
                {
                    SetPath(vm, id, path);
                }
                else
                {
                    vm.ReportUnavailable();
                }
            }
        }
        catch (Exception)
        {
            vm.ReportUnavailable();
        }
        finally
        {
            foreach (IStorageFile file in files)
            {
                file.Dispose();
            }
        }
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
