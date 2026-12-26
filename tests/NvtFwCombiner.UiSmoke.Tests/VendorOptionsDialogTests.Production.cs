// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Platform.Storage;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Bootstrap.Tests;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class VendorOptionsDialogTests
{
    /// <summary>Production confirmation offers the declared footer, sends only the current choice, and forgets it for the next output.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.StandardMerge, "sha256")]
    [InlineData(ExperienceIds.StandardMerge, null)]
    [InlineData(ExperienceIds.AbMerge, "checksum32")]
    [InlineData(ExperienceIds.AbMerge, null)]
    [InlineData(ExperienceIds.CtrlRamReplace, "sha256")]
    [InlineData(ExperienceIds.CtrlRamReplace, null)]
    [InlineData(ExperienceIds.GeneralMerge, "sha256")]
    [InlineData(ExperienceIds.GeneralMerge, null)]
    public async Task ProductionOutputUsesOnlyItsOwnFooterChoice(string mode, string? method)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        CliChoiceRecordingExecution? execution = null;
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            executionDecorator: inner => execution = new CliChoiceRecordingExecution(inner));
        await LoadProductionOutputAsync(host, workspace, mode);
        await OpenProductionOutputAsync(host.Shell, mode);
        host.Render();
        Assert.True(Vm(host).IsOpen);
        Assert.True(Section(host).IsEffectivelyVisible);
        Assert.Null(Vm(host).VendorOptions.FooterIntent);
        if (method is not null)
        {
            VendorCombo(host).SelectedItem = Vm(host).VendorOptions.Vendors.Single(entry => entry.Vendor?.Id == "inx");
            host.Render();
            VendorControls<ToggleSwitch>(host).Single().IsChecked = true;
            host.Render();
            VendorControls<ComboBox>(host).Single().SelectedItem = Vm(host).VendorOptions.Settings
                .Single(static row => row.IsChoice).Choices.Single(choice => choice.Value == method);
            host.Render();
        }
        Vm(host).SetBundleEnabled(false);
        await OutputDeliveryConfirmationModal.ConfirmPreparedLooseWithPickersAsync(Vm(host),
            () => Task.FromResult<string?>(workspace.PathFor("output.bin")),
            () => Task.FromResult<string?>(null));

        Assert.NotNull(execution);
        AcceptedCompositionExecutionRequest request = Assert.Single(execution.Requests);
        Assert.Equal(method is null ? null : new VendorFooterIntent("inx", "inx-footer", method), request.FooterIntent);
        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        await OpenProductionOutputAsync(host.Shell, mode);
        host.Render();
        Assert.True(Vm(host).IsOpen);
        Assert.Null(Vm(host).VendorOptions.FooterIntent);
        Assert.Null(Vm(host).VendorOptions.SelectedVendor?.Vendor);
        Assert.Empty(Vm(host).VendorOptions.Settings);
        Vm(host).CancelCommand.Execute(null);
    }

    /// <summary>The footer marks both names, but only an edit counts as an override in the bundle report.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VendorBundleReportsOnlyUserEdits(bool rename)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, null);
        OutputDeliveryConfirmationViewModel vm = Vm(host);
        vm.SetParentDirectory(workspace.Root);
        vm.SetBundleEnabled(true);
        string folder = vm.BundleFolderName;
        string automatic = Path.GetFileNameWithoutExtension(vm.OutputFileName) + "_INX.bin";
        VendorCombo(host).SelectedItem = vm.VendorOptions.Vendors.Single(entry => entry.Vendor?.Id == "inx");
        vm.VendorOptions.SetToggle("inx-footer", VendorFooterOptionIds.Enabled, true);
        if (rename)
        {
            vm.BeginOutputFileNameEdit();
            vm.SetOutputFileName("custom.bin");
            vm.CompleteOutputFileNameEdit();
        }
        string expected = rename ? "custom_INX.bin" : automatic;
        Assert.Equal(expected, vm.DeliveryOutputFileName);
        await vm.ConfirmBundleAsync();

        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        Assert.True(File.Exists(Path.Combine(workspace.Root, folder, expected)));
        using JsonDocument report = JsonDocument.Parse(host.Shell.Reports.LoadedReportJson);
        JsonElement naming = report.RootElement.GetProperty("OutputNaming");
        Assert.Equal(automatic, naming.GetProperty("AutomaticFileName").GetString());
        Assert.Equal(expected, naming.GetProperty("ActualFileName").GetString());
        Assert.Equal(rename, naming.GetProperty("IsExplicitOverride").GetBoolean());
    }

    /// <summary>A space in the draft is inside the marked filename used for bundle validation.</summary>
    [AvaloniaFact]
    public async Task VendorBundleKeepsConfirmationEnabledWhileTypingASpace()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, null);
        OutputDeliveryConfirmationViewModel vm = Vm(host);
        vm.SetParentDirectory(workspace.Root);
        vm.SetBundleEnabled(true);
        VendorCombo(host).SelectedItem = vm.VendorOptions.Vendors.Single(entry => entry.Vendor?.Id == "inx");
        vm.VendorOptions.SetToggle("inx-footer", VendorFooterOptionIds.Enabled, true);
        host.Render();

        OutputDeliveryConfirmationModal modal = Modal(host);
        Assert.True(modal.FindControl<Button>("EditOutputFileNameButton")!.Focus());
        host.Press(PhysicalKey.Enter);
        host.Window.KeyTextInput("Release ");
        host.Render();
        Assert.Equal("Release ", vm.OutputFileName);
        Assert.Equal("Release _INX", vm.DeliveryOutputFileName);
        Assert.Empty(vm.ValidationMessage);
        Assert.True(Confirm(host).IsEnabled);

        host.Window.KeyTextInput("1.bin");
        host.Render();
        host.Press(PhysicalKey.Enter);
        Assert.False(vm.IsOutputFileNameEditing);
        Assert.Equal("Release 1.bin", vm.OutputFileName);
        Assert.Equal("Release 1_INX.bin", modal.FindControl<SelectableTextBlock>("OutputFileNameDisplay")!.Text);
        Assert.True(Confirm(host).IsEnabled, vm.ValidationMessage);
    }

    /// <summary>The confirmed and save-picker names match footer delivery, including a repeated output.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.StandardMerge, false)]
    [InlineData(ExperienceIds.StandardMerge, true)]
    [InlineData(ExperienceIds.AbMerge, false)]
    [InlineData(ExperienceIds.AbMerge, true)]
    [InlineData(ExperienceIds.CtrlRamReplace, false)]
    [InlineData(ExperienceIds.CtrlRamReplace, true)]
    [InlineData(ExperienceIds.GeneralMerge, false)]
    [InlineData(ExperienceIds.GeneralMerge, true)]
    public async Task FooterDeliveryUsesTheConfirmedName(string mode, bool bundle)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        CliChoiceRecordingExecution? execution = null;
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            executionDecorator: inner => execution = new CliChoiceRecordingExecution(inner));
        await LoadProductionOutputAsync(host, workspace, mode);
        await OpenProductionOutputAsync(host.Shell, mode);
        OutputDeliveryConfirmationViewModel vm = Vm(host);
        vm.SetBundleEnabled(bundle);
        vm.SetParentDirectory(workspace.Root);
        vm.SetBundleFolderName("delivery");
        string plainName = bundle ? "output.bin" : vm.OutputFileName;
        string markedName = Path.GetFileNameWithoutExtension(plainName) + "_INX" + Path.GetExtension(plainName);
        vm.BeginOutputFileNameEdit();
        vm.SetOutputFileName(plainName);
        vm.CompleteOutputFileNameEdit();
        host.Render();
        SelectableTextBlock display = Modal(host).FindControl<SelectableTextBlock>("OutputFileNameDisplay")!;
        Assert.Equal(plainName, display.Text);
        VendorCombo(host).SelectedItem = vm.VendorOptions.Vendors.Single(entry => entry.Vendor?.Id == "inx");
        vm.VendorOptions.SetToggle("inx-footer", VendorFooterOptionIds.Enabled, true);
        host.Render();
        Assert.Equal(markedName, display.Text);
        vm.BeginOutputFileNameEdit();
        vm.SetOutputFileName(string.Empty);
        Assert.False(vm.CanConfirm);
        vm.CompleteOutputFileNameEdit();
        host.Render();
        Assert.Equal(markedName, display.Text);
        vm.VendorOptions.SetChoice("inx-footer", VendorFooterOptionIds.Method, null);
        host.Render();
        Assert.Equal(plainName, display.Text);
        vm.VendorOptions.SetChoice("inx-footer", VendorFooterOptionIds.Method, "sha256");
        vm.VendorOptions.SetToggle("inx-footer", VendorFooterOptionIds.Enabled, true);
        host.Render();
        Assert.Equal(markedName, display.Text);
        string confirmedPath = workspace.PathFor(bundle ? Path.Combine("delivery", display.Text!) : display.Text!);
        if (bundle)
        {
            await vm.ConfirmBundleAsync();
        }
        else
        {
            await OutputDeliveryConfirmationModal.ConfirmPreparedLooseWithPickersAsync(vm,
                () => Task.FromResult<string?>(confirmedPath), () => Task.FromResult<string?>(null));
        }
        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        Assert.True(File.Exists(confirmedPath));
        Assert.NotNull(execution);
        AcceptedCompositionExecutionRequest request = Assert.Single(execution.Requests);
        if (bundle) { Assert.Equal(markedName, Assert.IsType<RunDestination.Bundle>(request.Destination).Intent.OutputFileName); }
        else { Assert.Equal(new RunDestination.Loose(new OutputTarget.Automatic(workspace.Root)), request.Destination); }
        await OpenProductionOutputAsync(host.Shell, mode);
        vm.BeginOutputFileNameEdit();
        vm.SetOutputFileName(plainName);
        vm.CompleteOutputFileNameEdit();
        VendorCombo(host).SelectedItem = vm.VendorOptions.Vendors.Single(entry => entry.Vendor?.Id == "inx");
        vm.VendorOptions.SetToggle("inx-footer", VendorFooterOptionIds.Enabled, true);
        host.Render();
        Assert.Equal(Path.GetFileName(confirmedPath), display.Text);
        vm.SetBundleEnabled(false);
        using IStorageFile renamed = FirmwareBrowseProcessSmokeTests.CreateStorageItem<IStorageFile>(new Uri(workspace.PathFor("renamed.bin")));
        FirmwareBrowseProcessSmokeTests.StorageProviderProxy picker = FirmwareBrowseProcessSmokeTests.SetFilePicker(host.Window, [renamed]);
        Assert.True(Confirm(host).Focus());
        host.Press(PhysicalKey.Enter);
        Assert.Equal([Path.GetFileName(confirmedPath), "renamed_INX.bin"], picker.SaveRequests.Select(static request => request.SuggestedFileName));
        Assert.True(File.Exists(confirmedPath));
        vm.CancelCommand.Execute(null);
    }

    private static async Task LoadProductionOutputAsync(MergeOutputLayoutTestHost host, TempWorkspace workspace, string mode)
    {
        if (mode != ExperienceIds.CtrlRamReplace)
        {
            await host.LoadAsync(workspace, mode);
            return;
        }
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace", "nt51950-fw200-single-auto-prj-676-20260717");
        string Input(string id)
        {
            return CanonicalGoldenTestData.ArtifactPath(fixture.GetProperty("artifacts").EnumerateArray()
                .Single(artifact => artifact.GetProperty("artifactId").GetString() == id));
        }
        host.Shell.ShowHomeCommand.Execute(null);
        UiLaunchOptions options = UiLaunchOptions.Parse(["--workflow", "ctrlram-replace", "--ic", "NT51950", "--ic-num", "single",
            "--base", Input("expected-output"), "--ctrlram", "replace-ctrlram-nf=" + Input("postbuild-nf-ctrlram")]);
        await MainWindow.ApplyCtrlRamLaunchAsync(host.Shell, options.CtrlRam!, TestContext.Current.CancellationToken);
        await host.SettleAsync();
    }

    private static async Task OpenProductionOutputAsync(MainWindowViewModel shell, string mode)
    {
        if (mode == ExperienceIds.CtrlRamReplace)
        {
            Assert.True(await shell.Replace.RequestCtrlRamBuildSettingsAsync());
            shell.Replace.SelectCtrlRamFirmwareVersionPreserveCommand.Execute(null);
            return;
        }
        await shell.Merge.RequestBuildOutputDeliveryAsync();
    }
}
