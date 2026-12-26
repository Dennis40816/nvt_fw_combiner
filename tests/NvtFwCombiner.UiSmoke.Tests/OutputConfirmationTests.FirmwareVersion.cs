using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.FlashMaps;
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
            await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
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
}
