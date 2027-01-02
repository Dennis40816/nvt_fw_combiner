using System.Globalization;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class OutputConfirmationTests
{
    /// <summary>Standard Build settings explains unavailable Backup versions and retains the source detail for valid versions.</summary>
    [AvaloniaTheory]
    [InlineData(false, false, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, false)]
    [InlineData(false, true, true)]
    [InlineData(true, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    [InlineData(true, true, true)]
    public async Task StandardFirmwareVersionDetailMatchesBackupAvailability(bool validVersion, bool chinese, bool dark)
    {
        using TempWorkspace workspace = TempWorkspace.Create("standard-version-detail");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace,
            chinese: chinese, dark: dark);
        await host.LoadCtrlRamAsync();
        if (!validVersion)
        {
            byte[] bytes = File.ReadAllBytes(host.Shell.Replace.ReplaceBaseSlot.FilePath!);
            Assert.True(FirmwareConfigMetadataReader.TryReadBackup(bytes, out FirmwareConfigMetadata config));
            bytes[config.StructureStart + FirmwareConfigLayout.FirmwareVersionBarOffset] ^= 1;
            await host.Shell.WorkflowSession.SetSlotFileAsync(Domain.Composition.CompositionSlotIds.ReplaceBase,
                workspace.Write("base-version-unavailable.bin", bytes), TestContext.Current.CancellationToken);
            await host.SettleAsync();
        }

        Assert.True(await host.Shell.Replace.RequestCtrlRamBuildSettingsAsync());
        host.Render();
        OutputDeliveryConfirmationModal modal = Assert.Single(host.Window.GetVisualDescendants()
            .OfType<OutputDeliveryConfirmationModal>(), control => control.IsEffectivelyVisible);
        TextBlock value = modal.FindControl<TextBlock>("CtrlRamBaseVersionValue")!;
        TextBlock detail = Assert.Single(((StackPanel)value.Parent!).Children.OfType<TextBlock>(),
            block => block.Classes.Contains("detailText"));
        Assert.True(detail.IsEffectivelyVisible);
        Assert.Equal(validVersion, modal.FindControl<ToggleButton>("CtrlRamVersionEditChoice")!.IsEnabled);
        Assert.Equal(validVersion ? host.Shell.Replace.Text.CtrlRamFirmwareVersionSourceDetail
            : host.Shell.Replace.Text.Format("CtrlRamFirmwareVersionEditUnavailableDetail", "base-version-unavailable.bin"), detail.Text);
        if (!validVersion)
        {
            Assert.Equal("-- / --", value.Text);
            Assert.Equal(3, detail.Text!.Split('\n').Length);
        }
    }

    /// <summary>A version changed after a cancelled Save As is the version of the next Build.</summary>
    [AvaloniaFact]
    public async Task VersionChangedAfterCancelledSavePickerIsPreparedAgain()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ctrlram-version-again");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadCtrlRamAsync();
        Assert.True(await host.Shell.Replace.RequestCtrlRamBuildSettingsAsync());
        host.Render();
        OutputDeliveryConfirmationModal modal = Assert.Single(host.Window.GetVisualDescendants()
            .OfType<OutputDeliveryConfirmationModal>(), control => control.IsEffectivelyVisible);
        OutputDeliveryConfirmationViewModel delivery = Assert.IsType<OutputDeliveryConfirmationViewModel>(modal.DataContext);
        CtrlRamFirmwareVersionEditorViewModel editor = host.Shell.Replace.StandardVersionEditor!;
        // The first Continue keeps the version. Edit is chosen only after that Save As is cancelled.
        Assert.True(await delivery.PrepareModeSpecificAsync());
        await OutputDeliveryConfirmationModal.ConfirmPreparedLooseWithPickersAsync(delivery,
            static () => Task.FromResult<string?>(null), static () => Task.FromResult<string?>(null));
        host.Shell.Replace.SelectCtrlRamFirmwareVersionEditCommand.Execute(null);
        Assert.True(host.Shell.Replace.IsCtrlRamFirmwareVersionEditSelected);

        foreach (byte version in new byte[] { 0x11, 0x22 })
        {
            editor.VersionText = version.ToString("X2", CultureInfo.InvariantCulture);
            editor.SubVersionText = "01";
            Assert.True(await delivery.PrepareModeSpecificAsync());
            await OutputDeliveryConfirmationModal.ConfirmPreparedLooseWithPickersAsync(delivery,
                static () => Task.FromResult<string?>(null), static () => Task.FromResult<string?>(null));
            Assert.Equal(new CtrlRamFirmwareVersionDraftState(version, 0x01), host.Shell.Replace.CurrentCtrlRamDraft);
        }
    }
}
