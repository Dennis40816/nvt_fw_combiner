using Avalonia.Controls;
using Avalonia.Platform.Storage;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

internal static class FirmwareFilePickerDialogs
{
    public static async Task<string?> PickBundleParentDirectoryAsync(
        IStorageProvider storageProvider,
        string title)
    {
        IReadOnlyList<IStorageFolder> folders = await storageProvider.OpenFolderPickerAsync(
            new FolderPickerOpenOptions
            {
                Title = title,
                AllowMultiple = false,
            });
        return folders.Count == 1 ? folders[0].TryGetLocalPath() : null;
    }

    public static async Task<string?> PickFirmwareBinOpenFileAsync(
        IStorageProvider storageProvider,
        string title)
    {
        IReadOnlyList<IStorageFile> files = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = CreateFirmwareBinChoices(includeAllFiles: false),
        });

        return files.Count == 1 ? files[0].TryGetLocalPath() : null;
    }

    internal static async Task BrowseSlotAsync(
        Control owner, string slotId, Func<string> title,
        Func<IStorageProvider, string, Task<string?>> pickFile)
    {
        if (ShellViewModelLocator.Find(owner) is not { } shell ||
            TopLevel.GetTopLevel(owner) is not { } topLevel ||
            shell.WorkflowSession.BeginFirmwarePickerSelection(slotId, owner.DataContext!) is not { } selection)
        {
            return;
        }

        string? path = await pickFile(topLevel.StorageProvider, title());
        if (!string.IsNullOrWhiteSpace(path))
        {
            await shell.WorkflowSession.SetSlotFileFromPickerAsync(selection, path);
        }
    }

    public static Task<string?> PickMergedFirmwareOutputPathAsync(
        IStorageProvider storageProvider, string suggestedFileName)
    {
        return PickFirmwareBinOutputPathAsync(storageProvider, "Save merged firmware BIN", suggestedFileName);
    }

    public static Task<string?> PickAbAFlashCodeOutputPathAsync(
        IStorageProvider storageProvider, string suggestedFileName)
    {
        return PickFirmwareBinOutputPathAsync(storageProvider, "Save A FlashCode BIN", suggestedFileName);
    }

    public static Task<string?> PickReplacedFirmwareOutputPathAsync(
        IStorageProvider storageProvider, string suggestedFileName)
    {
        return PickFirmwareBinOutputPathAsync(storageProvider, "Save replaced firmware BIN", suggestedFileName);
    }

    public static Task<string?> PickEditedFirmwareOutputPathAsync(
        IStorageProvider storageProvider, string suggestedFileName)
    {
        return PickFirmwareBinOutputPathAsync(storageProvider, "Save edited firmware BIN as", suggestedFileName);
    }

    private static async Task<string?> PickFirmwareBinOutputPathAsync(
        IStorageProvider storageProvider,
        string title,
        string suggestedFileName)
    {
        IStorageFile? file = await storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedFileName,
            FileTypeChoices = CreateFirmwareBinChoices(),
        });

        return file?.TryGetLocalPath();
    }

    public static Task<IStorageFile?> PickRunReportSaveFileAsync(
        IStorageProvider storageProvider,
        string suggestedFileName)
    {
        return storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save run report JSON",
            SuggestedFileName = suggestedFileName,
            FileTypeChoices =
            [
                new FilePickerFileType("Run report JSON")
                {
                    Patterns = ["*.json"],
                    MimeTypes = ["application/json"],
                },
                FilePickerFileTypes.All,
            ],
        });
    }

    public static Task<IStorageFile?> PickDiagnosticsSaveFileAsync(
        IStorageProvider storageProvider,
        string suggestedFileName,
        ShellTextResources text)
    {
        return storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = text.SelectLanguage("Export system activity", "匯出系統活動"),
            SuggestedFileName = suggestedFileName,
            FileTypeChoices =
            [
                new FilePickerFileType(text.SelectLanguage("System diagnostics JSON", "系統診斷 JSON"))
                {
                    Patterns = ["*.json"],
                    MimeTypes = ["application/json"],
                },
                new FilePickerFileType(text.SelectLanguage(FilePickerFileTypes.All.Name, "所有檔案"))
                {
                    Patterns = FilePickerFileTypes.All.Patterns,
                    MimeTypes = FilePickerFileTypes.All.MimeTypes,
                    AppleUniformTypeIdentifiers = FilePickerFileTypes.All.AppleUniformTypeIdentifiers,
                },
            ],
        });
    }

    private static IReadOnlyList<FilePickerFileType> CreateFirmwareBinChoices(
        bool includeAllFiles = true)
    {
        var bin = new FilePickerFileType("Firmware BIN")
        {
            Patterns = ["*.bin"],
            MimeTypes = ["application/octet-stream"],
        };
        return includeAllFiles ? [bin, FilePickerFileTypes.All] : [bin];
    }
}
