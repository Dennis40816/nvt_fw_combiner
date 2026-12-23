// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Bootstrap.Tests;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class VendorOptionsDialogTests
{
    /// <summary>A DP footer, or a TP footer alone, turns the output switch on, and the next dialog starts on again.</summary>
    /// <remarks>Only the switch drops the proposed footer: vendor None keeps it, and off builds the plain output.</remarks>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.StandardMerge, "keep")]
    [InlineData(ExperienceIds.StandardMerge, "off")]
    [InlineData(ExperienceIds.StandardMerge, "crc32-off")]
    [InlineData(ExperienceIds.StandardMerge, "tp-keep")]
    [InlineData(ExperienceIds.StandardMerge, "none-keep")]
    [InlineData(ExperienceIds.StandardMerge, "none-off")]
    [InlineData(ExperienceIds.AbMerge, "keep")]
    [InlineData(ExperienceIds.AbMerge, "off")]
    [InlineData(ExperienceIds.AbMerge, "tp-keep")]
    public async Task MergeInputFooterTurnsTheOutputSwitchOn(string mode, string choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        CliChoiceRecordingExecution? execution = null;
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            executionDecorator: inner => execution = new CliChoiceRecordingExecution(inner));
        await LoadProductionOutputAsync(host, workspace, mode);
        FirmwareSlotViewModel carrier = choice == "tp-keep" ? MergeTpSlot(host, mode) : MergeDpSlot(host, mode);
        await SelectAsync(host, carrier.SlotId, CreateFooterBase(workspace, carrier.FilePath!));
        await OpenProductionOutputAsync(host.Shell, mode);
        AssertMergeFooterSwitch(host, on: true);
        OutputDeliveryConfirmationViewModel vm = Vm(host);

        if (choice == "crc32-off")
        {
            ComboBox method = Assert.Single(VendorControls<ComboBox>(host));
            method.SelectedItem = method.Items.Cast<VendorOptionChoice>().Single(static item => item.Value == "crc32");
            host.Render();
        }
        if (choice.StartsWith("none", StringComparison.Ordinal))
        {
            Select(host, null);
            host.Render();
            Assert.Null(vm.VendorOptions.SelectedVendor?.Vendor);
            Assert.True(Section(host).FindControl<ToggleSwitch>("RecalculateFooterSwitch") is { IsEffectivelyVisible: true, IsChecked: true });
            Assert.EndsWith("_INX.bin", vm.DeliveryOutputFileName, StringComparison.Ordinal);
        }
        bool keep = choice.EndsWith("keep", StringComparison.Ordinal);
        if (!keep)
        {
            Section(host).FindControl<ToggleSwitch>("RecalculateFooterSwitch")!.IsChecked = false;
            host.Render();
            // Nothing that refreshes the same open dialog turns the switch back on.
            VendorChoice inx = vm.VendorOptions.Vendors.Single(static entry => entry.Vendor?.Id == "inx").Vendor!;
            Select(host, null);
            Select(host, inx);
            vm.ApplyLanguageChanged();
            host.Render();
            Assert.False(Section(host).FindControl<ToggleSwitch>("RecalculateFooterSwitch")!.IsChecked);
            Assert.Equal(vm.OutputFileName, vm.DeliveryOutputFileName);
        }
        vm.SetBundleEnabled(false);
        string outputPath = workspace.PathFor(keep ? "output_INX.bin" : "output.bin");
        await OutputDeliveryConfirmationModal.ConfirmPreparedLooseWithPickersAsync(vm,
            () => Task.FromResult<string?>(outputPath), () => Task.FromResult<string?>(null));

        AcceptedCompositionExecutionRequest request = Assert.Single(Assert.IsType<CliChoiceRecordingExecution>(execution).Requests);
        Assert.Equal(keep ? new VendorFooterIntent("inx", "inx-footer", "checksum32") : null, request.FooterIntent);
        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        JsonElement goldenCase = CanonicalGoldenTestData.LoadDirectCase(mode,
            mode == ExperienceIds.AbMerge ? "nt51929-ab-t05-d06" : "nt51929-gen-flash");
        byte[] golden = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(goldenCase, "expected-output")));
        byte[] output = File.ReadAllBytes(outputPath);
        if (keep)
        {
            Assert.Equal(golden.Length + 16, output.Length);
            GoldenAssert.AssertEqualsGolden(golden, output[..golden.Length]);
            // Method code and value of the footer; the seven bytes before them are the build time.
            GoldenAssert.AssertEqualsGolden(ChecksumFooter.AppendTo(golden)[^9..], output[^9..]);
        }
        else
        {
            GoldenAssert.AssertEqualsGolden(golden, output);
        }

        await OpenProductionOutputAsync(host.Shell, mode);
        AssertMergeFooterSwitch(host, on: true);
        vm.CancelCommand.Execute(null);
    }

    /// <summary>The switch disappears when the footer input is removed or replaced, or when the IC or workflow changes.</summary>
    [AvaloniaTheory]
    [InlineData("replace")]
    [InlineData("remove")]
    [InlineData("ic")]
    [InlineData("workflow")]
    public async Task MergeFooterSwitchLeavesWithItsInput(string change)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadStandardAsync();
        string plainDp = MergeDpSlot(host, ExperienceIds.StandardMerge).FilePath!;
        await SelectAsync(host, CompositionSlotIds.MergeDp, CreateFooterBase(workspace, plainDp));
        await OpenProductionOutputAsync(host.Shell, ExperienceIds.StandardMerge);
        AssertMergeFooterSwitch(host, on: true);
        Vm(host).CancelCommand.Execute(null);

        string mode = ExperienceIds.StandardMerge;
        switch (change)
        {
            case "remove":
                await host.Shell.WorkflowSession.ClearSlotFileAsync(CompositionSlotIds.MergeDp, TestContext.Current.CancellationToken);
                await host.SettleAsync();
                await SelectAsync(host, CompositionSlotIds.MergeDp, plainDp);
                break;
            case "ic":
                await host.LoadStandardAsync("NT51951", "51951-dp-512k");
                break;
            case "workflow":
                host.Shell.ShowHomeCommand.Execute(null);
                host.Shell.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
                await host.LoadAbAsync();
                mode = ExperienceIds.AbMerge;
                break;
            default:
                await SelectAsync(host, CompositionSlotIds.MergeDp, plainDp);
                break;
        }

        await OpenProductionOutputAsync(host.Shell, mode);
        AssertMergeFooterSwitch(host, on: false);
        Vm(host).CancelCommand.Execute(null);
    }

    /// <summary>An unsupported DP method keeps the switch off even with a supported TP footer; both cards still show their footer.</summary>
    [AvaloniaFact]
    public async Task UnsupportedDpFooterKeepsTheSwitchOff()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadStandardAsync();
        FirmwareSlotViewModel dp = MergeDpSlot(host, ExperienceIds.StandardMerge);
        FirmwareSlotViewModel tp = MergeTpSlot(host, ExperienceIds.StandardMerge);
        await SelectAsync(host, dp.SlotId, CreateFooterBase(workspace, dp.FilePath!, 4, "sha256"));
        await SelectAsync(host, tp.SlotId, workspace.Write("tp-footer.bin", ChecksumFooter.AppendTo(File.ReadAllBytes(tp.FilePath!))));

        FirmwareSlotFactViewModel unsupported = Assert.Single(dp.FirmwareFacts, static fact => fact.Label == "INX Footer method");
        Assert.Equal("0x4", unsupported.Value);
        Assert.Equal(FirmwareSlotFactState.Warning, unsupported.State);
        Assert.Equal("0x0 checksum32", Assert.Single(tp.FirmwareFacts, static fact => fact.Label == "INX Footer method").Value);
        await OpenProductionOutputAsync(host.Shell, ExperienceIds.StandardMerge);
        AssertMergeFooterSwitch(host, on: false);
        Vm(host).CancelCommand.Execute(null);
    }

    private static FirmwareSlotViewModel MergeDpSlot(MergeOutputLayoutTestHost host, string mode)
    {
        return mode == ExperienceIds.AbMerge
            ? host.Shell.Merge.AbMergeSlotsByAddressSpace[CompositionAddressSpaceIds.DpAbInput]
            : host.Shell.Merge.MergeSlots.Single(static slot => slot.SlotId == CompositionSlotIds.MergeDp);
    }

    private static FirmwareSlotViewModel MergeTpSlot(MergeOutputLayoutTestHost host, string mode)
    {
        return mode == ExperienceIds.AbMerge
            ? host.Shell.Merge.AbMergeSlotsByAddressSpace[CompositionAddressSpaceIds.TpAInput]
            : host.Shell.Merge.MergeSlots.Single(static slot => slot.SlotId == CompositionSlotIds.MergeTp);
    }

    private static async Task SelectAsync(MergeOutputLayoutTestHost host, string slotId, string path)
    {
        await host.Shell.WorkflowSession.SetSlotFileAsync(slotId, path, TestContext.Current.CancellationToken);
        await host.SettleAsync();
    }

    private static void AssertMergeFooterSwitch(MergeOutputLayoutTestHost host, bool on)
    {
        host.Render();
        OutputDeliveryConfirmationViewModel vm = Vm(host);
        Assert.True(vm.IsOpen);
        ToggleSwitch? toggle = Section(host).FindControl<ToggleSwitch>("RecalculateFooterSwitch");
        Assert.Equal(on, toggle is { IsEffectivelyVisible: true, IsChecked: true });
        Assert.Equal(on, vm.VendorOptions.ShowsBaseFooter);
        Assert.Equal(on ? "inx" : null, vm.VendorOptions.SelectedVendor?.Vendor?.Id);
        Assert.Equal(on ? new VendorFooterIntent("inx", "inx-footer", "checksum32") : null, vm.VendorOptions.EffectiveFooter);
        Assert.Equal(on, vm.DeliveryOutputFileName.EndsWith("_INX.bin", StringComparison.Ordinal));
    }
}
