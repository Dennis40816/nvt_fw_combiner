using Avalonia.Controls;
using Avalonia.Platform.Storage;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia;

internal static class FirmwareFilePickerDialogs
{
    internal static async Task<string?> PickOpenRuleAsync(IStorageProvider storageProvider, ShellTextResources text)
    {
        IReadOnlyList<IStorageFile> files = await storageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = text.OpenRule,
            AllowMultiple = false,
            FileTypeFilter = [RuleFileType(text)],
        });
        return files.Count == 1 ? files[0].TryGetLocalPath() : null;
    }

    internal static async Task<string?> PickSaveRuleAsync(
        IStorageProvider storageProvider, ShellTextResources text, string suggestedFileName)
    {
        IStorageFile? file = await storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = text.SaveRule,
            SuggestedFileName = suggestedFileName,
            DefaultExtension = "json",
            FileTypeChoices = [RuleFileType(text)],
        });
        return file?.TryGetLocalPath();
    }

    private static FilePickerFileType RuleFileType(ShellTextResources text)
    {
        return new(text.Get("RuleJsonFileType")) { Patterns = ["*.json"], MimeTypes = ["application/json"] };
    }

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
        IStorageProvider storageProvider, string suggestedFileName, Func<string, string>? resolveName = null)
    {
        return PickFirmwareBinOutputPathAsync(storageProvider, ShellTextResources.Neutral.Get("SaveMergedFirmwareTitle"), suggestedFileName, resolveName);
    }

    public static Task<string?> PickAbAFlashCodeOutputPathAsync(
        IStorageProvider storageProvider, string suggestedFileName, Func<string, string>? resolveName = null)
    {
        return PickFirmwareBinOutputPathAsync(storageProvider, ShellTextResources.Neutral.Get("SaveAFlashCodeTitle"), suggestedFileName, resolveName);
    }

    public static Task<string?> PickReplacedFirmwareOutputPathAsync(
        IStorageProvider storageProvider, string suggestedFileName, Func<string, string>? resolveName = null)
    {
        return PickFirmwareBinOutputPathAsync(storageProvider, ShellTextResources.Neutral.Get("SaveReplacedFirmwareTitle"), suggestedFileName, resolveName);
    }

    public static Task<string?> PickEditedFirmwareOutputPathAsync(
        IStorageProvider storageProvider, string suggestedFileName)
    {
        return PickFirmwareBinOutputPathAsync(storageProvider, ShellTextResources.Neutral.Get("SaveEditedFirmwareTitle"), suggestedFileName);
    }

    private static async Task<string?> PickFirmwareBinOutputPathAsync(
        IStorageProvider storageProvider,
        string title,
        string suggestedFileName,
        Func<string, string>? resolveName = null)
    {
        while (true)
        {
            using IStorageFile? file = await storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = title,
                SuggestedFileName = suggestedFileName,
                FileTypeChoices = CreateFirmwareBinChoices(),
            });
            string? path = file?.TryGetLocalPath();
            if (path is null) { return null; }
            string name = Path.GetFileName(path);
            string deliveryName = resolveName?.Invoke(name) ?? name;
            if (StringComparer.Ordinal.Equals(name, deliveryName)) { return path; }
            // Ask the native picker to confirm the actual name and check its existing destination.
            suggestedFileName = deliveryName;
        }
    }

    public static Task<IStorageFile?> PickRunReportSaveFileAsync(
        IStorageProvider storageProvider,
        string suggestedFileName)
    {
        return storageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = ShellTextResources.Neutral.Get("SaveRunReportTitle"),
            SuggestedFileName = suggestedFileName,
            FileTypeChoices =
            [
                new FilePickerFileType(ShellTextResources.Neutral.Get("RunReportJsonFileType"))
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
            Title = text.Get("ExportSystemActivity"),
            SuggestedFileName = suggestedFileName,
            FileTypeChoices =
            [
                new FilePickerFileType(text.Get("DiagnosticsJsonFileType"))
                {
                    Patterns = ["*.json"],
                    MimeTypes = ["application/json"],
                },
                new FilePickerFileType(text.Get("AllFilesFileType"))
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
        var bin = new FilePickerFileType(ShellTextResources.Neutral.Get("FirmwareBinFileType"))
        {
            Patterns = ["*.bin"],
            MimeTypes = ["application/octet-stream"],
        };
        return includeAllFiles ? [bin, FilePickerFileTypes.All] : [bin];
    }
}
