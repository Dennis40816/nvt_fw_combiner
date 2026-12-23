using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using NvtFwCombiner.Application.Tests.UiPorts;
using NvtFwCombiner.Application.UiPorts;
using NvtFwCombiner.Bootstrap.Tests;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;
using static NvtFwCombiner.Application.Tests.UiPorts.VendorOptionsSamples;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class VendorOptionsDialogTests
{
    /// <summary>The switch follows the accepted Base: offered for a Base with a footer, gone after a plain Base.</summary>
    [AvaloniaFact]
    public async Task RecalculateSwitchFollowsTheAcceptedBase()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await LoadProductionOutputAsync(host, workspace, ExperienceIds.CtrlRamReplace);
        string plainBase = host.Shell.Replace.ReplaceBaseSlot.FilePath!;
        string footerBase = CreateFooterBase(workspace, plainBase);

        foreach ((string path, bool offered) in new[] { (footerBase, true), (plainBase, false) })
        {
            await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase, path, TestContext.Current.CancellationToken);
            await OpenProductionOutputAsync(host.Shell, ExperienceIds.CtrlRamReplace);
            host.Render();
            Assert.Equal(offered, Section(host).FindControl<ToggleSwitch>("RecalculateFooterSwitch")?.IsEffectivelyVisible == true);
            Assert.Equal(offered, Vm(host).DeliveryOutputFileName.EndsWith("_INX.bin", StringComparison.Ordinal));
            Assert.Equal(offered ? "inx" : null, Vm(host).VendorOptions.SelectedVendor?.Vendor?.Id);
            Assert.Equal(offered ? "INX" : "None", Assert.IsType<VendorListEntry>(VendorCombo(host).SelectedItem).Label);
            Assert.Null(Vm(host).VendorOptions.FooterIntent);
            if (offered)
            {
                ComboBox method = Assert.Single(VendorControls<ComboBox>(host));
                Assert.Equal("Footer method", AutomationProperties.GetName(method));
                Assert.Equal("checksum32", Assert.IsType<VendorOptionChoice>(method.SelectedItem).Value);
                host.Capture("n104-base-footer-vendor-method");
                Select(host, null);
                host.Shell.SelectedLanguage = "Traditional Chinese";
                host.Render();
                Assert.Null(Vm(host).VendorOptions.SelectedVendor?.Vendor);
                Assert.Empty(VendorControls<ComboBox>(host));
                host.Shell.SelectedLanguage = "English";
            }
            Vm(host).CancelCommand.Execute(null);
            Assert.Null(Vm(host).VendorOptions.SelectedVendor?.Vendor);
        }
    }

    /// <summary>Merge dialogs retain None and no method row when no input carries a footer.</summary>
    [AvaloniaTheory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.GeneralMerge)]
    public async Task MergeWithoutAnInputFooterPreselectsNoVendor(string mode)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await LoadProductionOutputAsync(host, workspace, mode);
        await OpenProductionOutputAsync(host.Shell, mode);
        host.Render();
        Assert.Null(Vm(host).VendorOptions.SelectedVendor?.Vendor);
        Assert.Equal("None", Assert.IsType<VendorListEntry>(VendorCombo(host).SelectedItem).Label);
        Assert.Empty(VendorControls<ComboBox>(host));
        Vm(host).CancelCommand.Execute(null);
    }

    /// <summary>Preselection and Base method authoring use the session and Cancel restores its opening values.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BaseVendorPreselectionRestoresOpeningValuesOnCancel(bool alreadySelected)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        FakeVendorOptionsSession session = Create();
        session.SelectedVendor = Vendors[0];
        session.SetChoice(FooterId, VendorFooterOptionIds.Method, "crc32");
        session.SelectedVendor = alreadySelected ? Vendors[0] : null;
        session.SetBaseFooter(new VendorFooterIntent("inx", FooterId, "checksum32"));
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        Assert.Equal(Vendors[0], session.SelectedVendor);
        Assert.Equal(alreadySelected ? "crc32" : "checksum32",
            Assert.IsType<VendorOptionChoice>(Assert.Single(VendorControls<ComboBox>(host)).SelectedItem).Value);
        Assert.False(Enabled(session));
        // A method already chosen for this vendor differs from the Base's, so the dialog shows it and the run uses it.
        Assert.Equal(alreadySelected ? new VendorFooterIntent("inx", FooterId, "crc32") : null,
            ((IVendorOptionsSession)session).FooterIntent);
        Section(host).FindControl<ToggleSwitch>("RecalculateFooterSwitch")!.IsChecked = false;
        host.Render();
        Assert.Empty(VendorControls<ComboBox>(host));
        Vm(host).CancelCommand.Execute(null);
        Assert.Equal(alreadySelected ? Vendors[0] : null, session.SelectedVendor);
        Assert.False(session.DisableFooter);
        session.SelectedVendor = Vendors[0];
        Assert.Equal("crc32", Method(session).Value);
    }

    /// <summary>The inherited-footer row is localized, starts on, writes suppression and rolls back on Cancel.</summary>
    [AvaloniaFact]
    public async Task RecalculateSwitchFollowsBaseAndExplicitFooterChoices()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        FakeVendorOptionsSession session = Create();
        await using MergeOutputLayoutTestHost host = await OpenAsync(workspace, session);
        ToggleSwitch toggle = Section(host).FindControl<ToggleSwitch>("RecalculateFooterSwitch")!;
        Assert.False(toggle.IsEffectivelyVisible);
        session.SetBaseFooter(new VendorFooterIntent("inx", "inx-footer", "checksum32"));
        host.Render();
        Assert.True(toggle.IsEffectivelyVisible);
        Assert.True(toggle.IsChecked);
        Assert.False(session.DisableFooter);
        Assert.Equal("Append footer", AutomationProperties.GetName(toggle));
        Assert.True(toggle.Focus());
        Press(host, Avalonia.Input.Key.Space, Avalonia.Input.PhysicalKey.Space);
        Assert.True(session.DisableFooter);
        toggle.IsChecked = true;
        host.Render();
        Assert.False(session.DisableFooter);
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        Assert.Equal("附加 footer", AutomationProperties.GetName(toggle));
        Select(host, Vendors[0]);
        Assert.Empty(VendorControls<ToggleSwitch>(host));
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, true);
        host.Render();
        Assert.False(toggle.IsEffectivelyVisible);
        Assert.Equal("附加 footer", AutomationProperties.GetName(Assert.Single(VendorControls<ToggleSwitch>(host))));
        _ = Assert.Single(VendorControls<ComboBox>(host));
        session.SetToggle(FooterId, VendorFooterOptionIds.Enabled, false);
        host.Render();
        Assert.True(toggle.IsEffectivelyVisible);
        toggle.IsChecked = false;
        Vm(host).CancelCommand.Execute(null);
        Assert.False(session.DisableFooter);
        session.SetBaseFooter(null);
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Render();
        Assert.False(toggle.IsEffectivelyVisible);
        Vm(host).CancelCommand.Execute(null);
    }

    /// <summary>Base-only naming and suppression survive the prepared Replace successor and reach the execution request.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task BaseFooterDeliveryFollowsRecalculateSwitch(bool disable, bool bundle)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        CliChoiceRecordingExecution? execution = null;
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            executionDecorator: inner => execution = new CliChoiceRecordingExecution(inner));
        await LoadProductionOutputAsync(host, workspace, ExperienceIds.CtrlRamReplace);
        string footerBase = CreateFooterBase(workspace, host.Shell.Replace.ReplaceBaseSlot.FilePath!);
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase, footerBase, TestContext.Current.CancellationToken);
        await OpenProductionOutputAsync(host.Shell, ExperienceIds.CtrlRamReplace);
        host.Render();
        OutputDeliveryConfirmationViewModel vm = Vm(host);
        string plainName = vm.OutputFileName;
        string markedName = Path.GetFileNameWithoutExtension(plainName) + "_INX.bin";
        SelectableTextBlock display = Modal(host).FindControl<SelectableTextBlock>("OutputFileNameDisplay")!;
        Assert.Null(vm.VendorOptions.FooterIntent);
        Assert.Equal("inx", vm.VendorOptions.SelectedVendor?.Vendor?.Id);
        Assert.Equal("checksum32", Assert.IsType<VendorOptionChoice>(Assert.Single(VendorControls<ComboBox>(host)).SelectedItem).Value);
        Assert.True(Section(host).FindControl<ToggleSwitch>("RecalculateFooterSwitch")!.IsChecked);
        Assert.Equal(markedName, display.Text);
        Section(host).FindControl<ToggleSwitch>("RecalculateFooterSwitch")!.IsChecked = !disable;
        host.Render();
        string expectedName = disable ? plainName : markedName;
        Assert.Equal(expectedName, display.Text);
        Assert.Null(vm.VendorOptions.FooterIntent);
        vm.SetBundleEnabled(bundle);
        vm.SetParentDirectory(workspace.Root);
        vm.SetBundleFolderName("base-footer");
        if (bundle)
        {
            await vm.ConfirmBundleAsync();
        }
        else
        {
            await OutputDeliveryConfirmationModal.ConfirmPreparedLooseWithPickersAsync(vm,
                () => Task.FromResult<string?>(workspace.PathFor(expectedName)), () => Task.FromResult<string?>(null));
        }
        AcceptedCompositionExecutionRequest request = Assert.Single(Assert.IsType<CliChoiceRecordingExecution>(execution).Requests);
        Assert.Equal(disable, request.DisableFooter);
        Assert.Null(request.FooterIntent);
        if (bundle) { Assert.Equal(expectedName, Assert.IsType<RunDestination.Bundle>(request.Destination).Intent.OutputFileName); }
        else { Assert.Equal(new RunDestination.Loose(new OutputTarget.Automatic(workspace.Root)), request.Destination); }
        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        Assert.True(File.Exists(workspace.PathFor(bundle ? Path.Combine("base-footer", expectedName) : expectedName)));
        await OpenProductionOutputAsync(host.Shell, ExperienceIds.CtrlRamReplace);
        host.Render();
        Assert.True(Section(host).FindControl<ToggleSwitch>("RecalculateFooterSwitch")!.IsChecked);
        Assert.Equal(markedName, display.Text);
        vm.CancelCommand.Execute(null);
    }

    /// <summary>Another method chosen on the Base footer is the one the run records and writes into the output.</summary>
    [AvaloniaFact]
    public async Task ChangedBaseFooterMethodReachesTheOutput()
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        CliChoiceRecordingExecution? execution = null;
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            executionDecorator: inner => execution = new CliChoiceRecordingExecution(inner));
        await LoadProductionOutputAsync(host, workspace, ExperienceIds.CtrlRamReplace);
        string footerBase = CreateFooterBase(workspace, host.Shell.Replace.ReplaceBaseSlot.FilePath!);
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase, footerBase, TestContext.Current.CancellationToken);
        await OpenProductionOutputAsync(host.Shell, ExperienceIds.CtrlRamReplace);
        host.Render();
        OutputDeliveryConfirmationViewModel vm = Vm(host);
        ComboBox method = Assert.Single(VendorControls<ComboBox>(host));
        VendorOptionChoice inherited = Assert.IsType<VendorOptionChoice>(method.SelectedItem);
        method.SelectedItem = method.Items.Cast<VendorOptionChoice>().Single(static choice => choice.Value == "crc32");
        host.Render();
        VendorFooterIntent chosen = new("inx", "inx-footer", "crc32");
        Assert.Equal(chosen, vm.VendorOptions.FooterIntent);
        method.SelectedItem = inherited;
        host.Render();
        Assert.Null(vm.VendorOptions.FooterIntent);
        method.SelectedItem = method.Items.Cast<VendorOptionChoice>().Single(static choice => choice.Value == "crc32");
        host.Render();
        Assert.True(Section(host).FindControl<ToggleSwitch>("RecalculateFooterSwitch")!.IsEffectivelyVisible);
        string outputName = Path.GetFileNameWithoutExtension(vm.OutputFileName) + "_INX.bin";
        await OutputDeliveryConfirmationModal.ConfirmPreparedLooseWithPickersAsync(vm,
            () => Task.FromResult<string?>(workspace.PathFor(outputName)), () => Task.FromResult<string?>(null));
        AcceptedCompositionExecutionRequest request = Assert.Single(Assert.IsType<CliChoiceRecordingExecution>(execution).Requests);
        Assert.Equal(chosen, request.FooterIntent);
        Assert.True(host.Shell.RunSession.LastRunResult.Succeeded, host.Shell.RunSession.LastRunResult.Detail);
        byte[] output = await File.ReadAllBytesAsync(workspace.PathFor(outputName), TestContext.Current.CancellationToken);
        // The footer is the last 16 bytes: seven BCD date/time bytes, then the method code (crc32 is 1).
        Assert.Equal(1, output[^9]);
    }

    private static string CreateFooterBase(TempWorkspace workspace, string plainBase,
        byte methodCode = 0, string algorithm = "checksum32")
    {
        byte[] payload = File.ReadAllBytes(plainBase);
        CompositionExecutionResult footer = CompositionEngine.FinishVendorFooter(
            CompositionExecutionResult.Succeeded(payload, []), new VendorFooterDefinition(methodCode, algorithm, "INX"),
            CompositionAddressSpaceIds.OutputImage, new DateTimeOffset(2026, 12, 18, 10, 20, 30, TimeSpan.Zero),
            TestContext.Current.CancellationToken);
        Assert.Equal(CompositionExecutionStatus.Succeeded, footer.Status);
        return workspace.Write("base-footer.bin", footer.OutputBytes.ToArray());
    }
}
