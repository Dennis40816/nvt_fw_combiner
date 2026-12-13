using System.Reflection;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class FirmwareBrowseProcessSmokeTests
{
    /// <summary>Both pickers suggest the displayed names and cancelling either leaves the destination empty.</summary>
    [AvaloniaTheory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task CancelMainOrAttachmentWritesNeitherBin(int cancelAt)
    {
        using TempWorkspace workspace = TempWorkspace.Create("save-as");
        using TempWorkspace output = TempWorkspace.Create("save-as-output");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadAbAsync();
        await host.OpenBuildDialogAsync();
        host.Shell.OutputDelivery.SetBundleEnabled(false);
        host.Shell.OutputDelivery.SetAdditionalDeliveryEnabled(true);
        host.Render();
        OutputDeliveryConfirmationModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>());
        string?[] names = [modal.FindControl<SelectableTextBlock>("OutputFileNameDisplay")!.Text,
            modal.FindControl<SelectableTextBlock>("AdditionalOutputFileNameDisplay")!.Text];
        using IStorageFile file = CreateStorageItem<IStorageFile>(new Uri(output.PathFor("main.bin")));
        StorageProviderProxy provider = SetFilePicker(host.Window, cancelAt == 1 ? [] : [file]);
        Button confirm = modal.FindControl<Button>("ConfirmButton")!;
        Assert.True(confirm.Focus());
        UiRunResultViewModel before = host.Shell.RunSession.LastRunResult;
        host.Press(PhysicalKey.Enter);

        List<FilePickerSaveOptions> requests = provider.SaveRequests;
        Assert.NotEqual(names[0], names[1]);
        Assert.Equal(names[..cancelAt], requests.Select(request => request.SuggestedFileName));
        Assert.All(requests, request => AssertFirmwareBinChoice(request.FileTypeChoices![0]));
        Assert.True(confirm.IsEffectivelyVisible && confirm.IsEffectivelyEnabled);
        Assert.Empty(Directory.EnumerateFileSystemEntries(output.Root));
        Assert.Same(before, host.Shell.RunSession.LastRunResult);
    }

    internal static StorageProviderProxy SetFilePicker(TopLevel window, IReadOnlyList<IStorageFile> files)
    {
        IStorageProvider provider = CreateStorageProvider(fileResults: files);
        // Avalonia 12 caches the provider per TopLevel and exposes only a getter.
        typeof(TopLevel).GetField("_storageProvider", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(window, provider);
        return (StorageProviderProxy)provider;
    }
}
