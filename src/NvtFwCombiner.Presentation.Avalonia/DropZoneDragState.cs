using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

internal static class DropZoneDragState
{
    private const string DragActiveClass = "dragActive";

    public static bool ApplyFileDropEffect(DragEventArgs e)
    {
        bool canDrop = e.DataTransfer.Contains(DataFormat.File);
        e.DragEffects = canDrop ? DragDropEffects.Copy : DragDropEffects.None;
        return canDrop;
    }

    public static string? GetSingleLocalFile(DragEventArgs e, MainWindowViewModel? shell)
    {
        e.Handled = true;
        IReadOnlyList<IStorageItem> items = e.DataTransfer.TryGetFiles() ?? [];
        string? path = items is [IStorageFile file] ? file.TryGetLocalPath() : null;
        if (!string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        string names = string.Join(", ", items.OfType<IStorageFile>().Select(static item => item.Name));
        shell?.Reports.SetShellToast(shell.Text.FileDropRejectedTitle,
            ShellTextResources.FactsAndAction(shell.Text.FileFact(names), shell.Text.FileDropRejectedDetail));
        return null;
    }

    public static void SetActive(object? sender, bool isActive)
    {
        (sender as Control)?.Classes.Set(DragActiveClass, isActive);
    }
}
