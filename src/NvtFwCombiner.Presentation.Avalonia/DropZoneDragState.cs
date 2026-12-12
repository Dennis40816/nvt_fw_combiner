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

    public static SingleLocalFileDropSelection GetSingleLocalFile(DragEventArgs e)
    {
        return new(e.DataTransfer.TryGetFiles() is [IStorageFile file] ? file.TryGetLocalPath() : null);
    }

    public static string? GetSingleLocalFile(DragEventArgs e, MainWindowViewModel shell)
    {
        SingleLocalFileDropSelection selection = GetSingleLocalFile(e);
        e.Handled = true;
        if (selection.IsAccepted)
        {
            return selection.Path;
        }

        shell.Reports.SetShellToast(shell.Text.FileDropRejectedTitle, shell.Text.FileDropRejectedDetail);
        return null;
    }

    public static void SetActive(object? sender, bool isActive)
    {
        (sender as Control)?.Classes.Set(DragActiveClass, isActive);
    }
}

internal readonly record struct SingleLocalFileDropSelection(string? Path)
{
    public bool IsAccepted => !string.IsNullOrWhiteSpace(Path);
}
