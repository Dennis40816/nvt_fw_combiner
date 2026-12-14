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
        string? path = e.DataTransfer.TryGetFiles() is [IStorageFile file] ? file.TryGetLocalPath() : null;
        if (!string.IsNullOrWhiteSpace(path))
        {
            return path;
        }

        shell?.Reports.SetShellToast(shell.Text.FileDropRejectedTitle, shell.Text.FileDropRejectedDetail);
        return null;
    }

    public static void SetActive(object? sender, bool isActive)
    {
        (sender as Control)?.Classes.Set(DragActiveClass, isActive);
    }
}
