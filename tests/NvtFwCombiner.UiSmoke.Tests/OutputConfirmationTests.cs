using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Real accepted proposals rendered in all approved delivery states.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed partial class OutputConfirmationTests
{
    /// <summary>IC labels use the TT suffix while both pickers retain canonical ids.</summary>
    [AvaloniaFact]
    public async Task IcPickerLabelsPreserveCanonicalSelection()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ic-picker-labels");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        WorkflowSessionPresentationViewModel session = host.Shell.WorkflowSession;
        ComboBox picker = Assert.Single(host.Window.GetVisualDescendants().OfType<ComboBox>(),
            static control => control.Name == "WorkflowIcPicker");
        Assert.Contains(picker.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.Text == "NT51929TT");
        Assert.All(session.IcChoices, static id =>
            Assert.Equal(id == "NT51928" ? id : id + "TT", IcDisplayConverters.GetDisplayName(id)));

        picker.SelectedItem = "NT51927";
        host.Render();

        Assert.Equal("NT51927", session.SelectedIc);
        Assert.Equal("NT51927", picker.SelectedItem);
        Assert.Equal(session.IcChoices, picker.Items.Cast<string>());
        Assert.DoesNotContain("NT51927TT", session.IcChoices);
        Assert.Contains(picker.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.Text == "NT51927TT");
        Assert.Equal("NT51927TT", AutomationProperties.GetName(picker));
        Assert.StartsWith("NT51927TT", AutomationProperties.GetHelpText(picker), StringComparison.Ordinal);
        ToolTip.SetIsOpen(picker, true);
        host.Render();
        ToolTip tooltip = Assert.IsType<ToolTip>(ToolTip.GetTip(picker));
        Control tooltipContent = Assert.IsType<Control>(tooltip.Content, exactMatch: false);
        Assert.Contains(tooltipContent.GetLogicalDescendants().OfType<TextBlock>(),
            static text => text.Text == "NT51927TT");
        ToolTip.SetIsOpen(picker, false);

        picker.IsDropDownOpen = true;
        host.Render();
        ComboBoxItem item = Assert.IsType<ComboBoxItem>(picker.ContainerFromItem("NT51927"));
        Assert.Contains(item.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.Text == "NT51927TT");
        Assert.Equal("NT51927TT", AutomationProperties.GetName(item));
        picker.IsDropDownOpen = false;

        host.Shell.ShowHomeCommand.Execute(null);
        host.Shell.BeginNormalMergeFromHomeCommand.Execute(null);
        session.WorkflowContextSetup.SelectedIc = "NT51927";
        host.Render();
        WorkflowContextSetupModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<WorkflowContextSetupModal>());
        ComboBox draftPicker = Assert.Single(modal.GetVisualDescendants().OfType<ComboBox>(),
            control => ReferenceEquals(control.ItemsSource, session.WorkflowContextSetup.IcChoices));
        Assert.Equal("NT51927", draftPicker.SelectedItem);
        Assert.Equal("NT51927", session.WorkflowContextSetup.SelectedIc);
        Assert.Contains(draftPicker.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.Text == "NT51927TT");
    }

    /// <summary>The shell picker loads the selected IC and preserves the catalog and confirmation displays.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WorkflowIcPickerLoadsSelectionAndPreservesMatrixAndConfirmation(bool darkChinese)
    {
        using var workspace = TempWorkspace.Create("workflow-ic-picker");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace,
            dark: darkChinese, chinese: darkChinese);
        string theme = darkChinese ? "dark-zh" : "light-en";
        host.Shell.SelectedTheme = darkChinese ? "Dark" : "Light";
        host.Render();
        ComboBox picker = Assert.Single(host.Window.GetVisualDescendants().OfType<ComboBox>(),
            static control => control.Name == "WorkflowIcPicker");
        Assert.Equal(154, picker.Width);
        Assert.Equal("NT51929", picker.SelectedItem);
        Assert.True(picker.Focus(NavigationMethod.Tab));
        host.Window.KeyTextInput("NT51932");
        await host.SettleAsync();
        WorkflowSessionPresentationViewModel session = host.Shell.WorkflowSession;
        Assert.Equal(session.IcChoices, picker.Items.Cast<string>());
        Assert.Equal("NT51932", picker.SelectedItem);
        Assert.Equal("NT51932TT", AutomationProperties.GetName(picker));
        Assert.Equal("NT51932", session.SelectedIc);
        Assert.Equal("NT51932", session.GetWorkflowPageIc(WorkflowInspectionOwner.Merge));
        Assert.Contains("NT51932", session.DeviceContextStatus, StringComparison.Ordinal);
        host.Capture($"workflow-ic-{theme}-picker");
        picker.IsDropDownOpen = true;
        host.Render();
        ComboBoxItem item = Assert.IsType<ComboBoxItem>(picker.ContainerFromItem("NT51932"));
        Assert.Equal("NT51932TT", AutomationProperties.GetName(item));
        Assert.Equal("NT51932TT", Assert.Single(item.GetVisualDescendants().OfType<TextBlock>()).Text);
        picker.IsDropDownOpen = false;

        host.Shell.OpenSettingsCommand.Execute(null);
        host.Shell.Settings.SelectSectionCommand.Execute(SettingsSection.SupportMatrix);
        host.Render();
        PresentationHostServices reference = await ReportControlTestHost.CreateServicesAsync(workspace);
        await foreach (CanonicalCapabilityCatalogLoadUpdate update in reference.CanonicalCatalogLoader.LoadAsync(
            TestContext.Current.CancellationToken))
        {
            _ = update;
        }

        Assert.Equal(reference.Composition.Capabilities.GetIcIds(), session.IcChoices);
        Assert.Equal(reference.Composition.Capabilities.GetIcFamilySummary("NT51932"), session.SelectedIcFamilySummary);
        var baseline = new SupportMatrixPresentationViewModel(reference.SupportMatrix);
        baseline.Refresh(host.Shell.Text);
        Assert.NotEmpty(baseline.IcRows);
        ObservableCollection<SupportMatrixIcRowViewModel> rows = host.Shell.Settings.SupportMatrix.IcRows;
        Assert.Equal(baseline.IcRows.SelectMany(static item => item.Cells)
                .Select(static cell => (cell.IcId, cell.WorkflowLabel, cell.StatusLabel, cell.AccessibleLabel)),
            rows.SelectMany(static item => item.Cells)
                .Select(static cell => (cell.IcId, cell.WorkflowLabel, cell.StatusLabel, cell.AccessibleLabel)));
        SupportMatrixIcRowViewModel row = Assert.Single(rows, static row => row.IcId == "NT51929");
        Assert.Equal(darkChinese ? "可用" : "Available", row.Cells[0].StatusLabel);
        Assert.All(rows.SelectMany(static item => item.Cells),
            cell => Assert.DoesNotContain(host.Shell.Text.SupportMatrixContractOnlyLabel, cell.StatusLabel, StringComparison.Ordinal));
        host.Capture($"workflow-ic-{theme}-matrix");
        host.Shell.Settings.SupportMatrix.ShowDeveloperDetails = true;
        host.Render();
        SupportMatrixCellViewModel reviewed = Assert.Single(rows, static row => row.IcId == "NT51932").Cells[0];
        Assert.Equal(SupportMatrixCellStatus.ReviewedEvidence, reviewed.Status);
        Assert.True(reviewed.IsReviewedEvidence);
        Assert.False(reviewed.IsContractOnly);
        Border cell = Assert.Single(host.Window.GetVisualDescendants().OfType<Border>(),
            control => control.Classes.Contains("supportMatrixCell") && ReferenceEquals(control.DataContext, reviewed));
        Assert.Contains("reviewed", cell.Classes);
        Assert.DoesNotContain("contract", cell.Classes);
        host.Shell.CloseSettingsCommand.Execute(null);

        CompositionHostServices services = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CompositionOutputBundleProposal proposal = await PrepareLegacyProposalAsync(services, workspace);
        host.Shell.OutputDelivery.Open(new OutputDeliveryRequest(proposal, false, null, () => true,
            null, null, null, _ => Task.CompletedTask));
        host.Render();
        OutputDeliveryConfirmationModal modal = Assert.Single(host.Window.GetVisualDescendants().OfType<OutputDeliveryConfirmationModal>());
        TextBlock target = modal.FindControl<TextBlock>("OutputTargetValue")!;
        Assert.True(target.IsEffectivelyVisible);
        Assert.Contains(session.SelectedIc, target.Text, StringComparison.Ordinal);
        Assert.True(host.Shell.OutputDelivery.CanConfirm);
        host.Capture($"workflow-ic-{theme}-confirmation");
        host.Shell.OutputDelivery.CancelCommand.Execute(null);
    }

    /// <summary>A completed preparation cannot be applied to a later output confirmation.</summary>
    [Fact]
    public async Task OutputPreparationRejectsCancelledAndReopenedRequest()
    {
        using TempWorkspace workspace = TempWorkspace.Create("confirmation-prepare-race");
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CompositionOutputBundleProposal proposal = await PrepareLegacyProposalAsync(host, workspace);
        var vm = new OutputDeliveryConfirmationViewModel(host.CompositionOutputNaming,
            () => ShellTextResources.For(ShellLanguage.English));
        var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = new OutputDeliveryRequest(proposal, false, null, () => true, null,
            () => release.Task, null, _ => Task.CompletedTask);
        vm.Open(request);

        Task<bool> preparation = vm.PrepareModeSpecificAsync();
        vm.CancelCommand.Execute(null);
        vm.Open(request);
        release.SetResult(true);

        Assert.False(await preparation);
        Assert.True(vm.IsOpen);
    }

    /// <summary>Shared modal admission rejects pending preparation after a newer Open or Cancel.</summary>
    [Fact]
    public async Task OutputConfirmationPreparationGenerationRejectsSupersededOpen()
    {
        using TempWorkspace workspace = TempWorkspace.Create("confirmation-generation");
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CompositionOutputBundleProposal proposal = await PrepareLegacyProposalAsync(host, workspace);
        var vm = new OutputDeliveryConfirmationViewModel(host.CompositionOutputNaming, () => ShellTextResources.For(ShellLanguage.English));
        long pending = vm.BeginPreparation();
        Assert.True(vm.IsPreparationCurrent(pending));
        vm.Open(new OutputDeliveryRequest(proposal, false, null, () => true, null, null, null, _ => Task.CompletedTask));
        Assert.False(vm.IsPreparationCurrent(pending));
        long second = vm.BeginPreparation();
        vm.CancelCommand.Execute(null);
        Assert.False(vm.IsPreparationCurrent(second));
    }

    /// <summary>Real confirmation cannot execute an old request after asynchronous freshness yields.</summary>
    [Theory]
    [InlineData("reopen")]
    [InlineData("cancel")]
    [InlineData("session")]
    [InlineData("config")]
    public async Task OutputConfirmationFreshnessRechecksOwnership(string change)
    {
        using TempWorkspace workspace = TempWorkspace.Create("confirmation-race");
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CompositionOutputBundleProposal proposal = await PrepareLegacyProposalAsync(host, workspace);
        var naming = new DelayedConfirmationNaming(host.CompositionOutputNaming);
        var vm = new OutputDeliveryConfirmationViewModel(naming, () => ShellTextResources.For(ShellLanguage.English));
        bool current = true;
        int executions = 0;
        var request = new OutputDeliveryRequest(proposal, false, null, () => current, null, null, null,
            _ => { executions++; return Task.CompletedTask; });
        vm.Open(request);
        Task confirmation = vm.ConfirmLooseAsync(workspace.PathFor("output.bin"), null, true, false, prepareModeSpecific: false);
        await naming.Entered.Task;
        if (change == "reopen") { vm.Open(request with { IsReplaceOutput = true }); }
        if (change == "cancel") { vm.CancelCommand.Execute(null); }
        if (change == "session") { current = false; }
        naming.Completed.SetResult(change != "config");
        await confirmation;
        Assert.Equal(0, executions);
        if (change is "session" or "config")
        {
            Assert.False(vm.CanConfirm);
            Assert.True(vm.HasValidationMessage);
            vm.ApplyLanguageChanged();
            vm.SetBundleEnabled(true);
            Assert.True(vm.HasValidationMessage);
            vm.SetBundleEnabled(false);
            Assert.True(vm.HasValidationMessage);
            Assert.False(vm.CanConfirm);
        }
        if (change == "reopen") { Assert.True(vm.IsOpen); Assert.True(vm.IsReplaceOutput); }
    }

    /// <summary>A picker result cannot execute either a canceled request or its reopened successor.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OutputPickerRejectsCancelAndReopen(bool reopen)
    {
        using TempWorkspace workspace = TempWorkspace.Create("confirmation-picker-race");
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CompositionOutputBundleProposal proposal = await PrepareLegacyProposalAsync(host, workspace);
        var vm = new OutputDeliveryConfirmationViewModel(host.CompositionOutputNaming,
            () => ShellTextResources.For(ShellLanguage.English));
        int executions = 0;
        var request = new OutputDeliveryRequest(proposal, false, null, () => true, null, null, null,
            _ => { executions++; return Task.CompletedTask; });
        vm.Open(request);
        var picker = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task confirmation = OutputDeliveryConfirmationModal.ConfirmPreparedLooseWithPickersAsync(vm,
            () => picker.Task, () => throw new InvalidOperationException("No additional output was requested."));
        Assert.False(confirmation.IsCompleted);
        vm.CancelCommand.Execute(null);
        if (reopen) { vm.Open(request); }
        picker.SetResult(workspace.PathFor("obsolete.bin"));
        await confirmation;

        Assert.Equal(0, executions);
        Assert.Equal(reopen, vm.IsOpen);
        Assert.False(File.Exists(workspace.PathFor("obsolete.bin")));
    }

    /// <summary>A folder picker belongs to the confirmation that opened it.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ParentDirectoryPickerRejectsCancelAndReopen(bool reopen)
    {
        using TempWorkspace workspace = TempWorkspace.Create("confirmation-directory-race");
        CompositionHostServices host = CompositionHostServices.Create(IsolatedLocalState.CreateDirectory());
        CompositionOutputBundleProposal proposal = await PrepareLegacyProposalAsync(host, workspace);
        var vm = new OutputDeliveryConfirmationViewModel(host.CompositionOutputNaming,
            () => ShellTextResources.For(ShellLanguage.English));
        var request = new OutputDeliveryRequest(proposal, false, null, () => true, null, null, null,
            _ => Task.CompletedTask);
        vm.Open(request);
        string original = vm.ParentDirectory;
        var picker = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task selection = OutputDeliveryConfirmationModal.ChooseParentWithPickerAsync(vm, () => picker.Task);
        vm.CancelCommand.Execute(null);
        if (reopen) { vm.Open(request); }
        picker.SetResult(workspace.Root);
        await selection;

        Assert.Equal(original, vm.ParentDirectory);
        Assert.Equal(reopen, vm.IsOpen);
    }

    private static async Task<CompositionOutputBundleProposal> PrepareLegacyProposalAsync(CompositionHostServices host, TempWorkspace workspace)
    {
        CompiledAuthoringSessionPreparation prepared = host.AbMergeAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.AbMerge), "NT51932", null,
            [new("tp-a-input", workspace.PathFor("a.bin"), CreateLegacyTp()), new("tp-b-input", workspace.PathFor("b.bin"), CreateLegacyTp())], AbMergeDpMode.Dummy);
        Assert.True(prepared.Succeeded);
        return await host.CompositionOutputNaming.PrepareBundleProposalAsync(prepared.Snapshot!, TestContext.Current.CancellationToken);
    }

    private static byte[] CreateLegacyTp()
    {
        byte[] tp = new byte[0x40000];
        tp[0x36001] = 0xFF;
        tp[0x36017] = 1;
        new byte[] { 0, 0x4E, 0x56, 0x54 }.CopyTo(tp, 0x36FFC);
        return tp;
    }

    private sealed class DelayedConfirmationNaming(ICompositionOutputNaming inner) : ICompositionOutputNaming
    {
        /// <summary>Forwards snapshot-aware preparation without changing the existing test gate.</summary>
        public ValueTask<CompositionOutputBundleProposal> PrepareBundleProposalAsync(
            ActiveSessionSnapshot acceptedSession, CompositionOutputPreparation outputPreparation,
            CompositionIssueSnapshot issues, CancellationToken cancellationToken)
        {
            return inner.PrepareBundleProposalAsync(acceptedSession, outputPreparation, issues, cancellationToken);
        }

        /// <summary>Forwards snapshot-aware freshness without changing the existing test gate.</summary>
        public ValueTask<bool> IsProposalCurrentAsync(CompositionOutputBundleProposal proposal,
            CompositionIssueSnapshot currentIssues, CancellationToken cancellationToken)
        {
            return inner.IsProposalCurrentAsync(proposal, currentIssues, cancellationToken);
        }

        public CompositionOutputBundleValidationIssue? ValidateName(string value)
        {
            return inner.ValidateName(value);
        }

        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource<bool> Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async ValueTask<bool> IsProposalCurrentAsync(CompositionOutputBundleProposal proposal, CancellationToken cancellationToken)
        {
            Entered.SetResult();
            return await Completed.Task.WaitAsync(cancellationToken);
        }
        public ValueTask<CompositionOutputBundleProposal> PrepareBundleProposalAsync(ActiveSessionSnapshot session, CancellationToken cancellationToken, CtrlRamFirmwareVersionDraftState? edit = null)
        {
            return inner.PrepareBundleProposalAsync(session, cancellationToken, edit);
        }
        public CompositionOutputPreparation ResolveAcceptedOutput(ActiveSessionSnapshot session, CtrlRamFirmwareVersionDraftState? edit = null)
        {
            return inner.ResolveAcceptedOutput(session, edit);
        }
        public CompositionOutputBundleProposal ResolveAcceptedBundleProposal(ActiveSessionSnapshot session, CtrlRamFirmwareVersionDraftState? edit = null)
        {
            return inner.ResolveAcceptedBundleProposal(session, edit);
        }
        public CompositionOutputBundleDestinationValidation ValidateBundleDestination(CompositionOutputBundleIntent intent)
        {
            return inner.ValidateBundleDestination(intent);
        }
        public ValueTask<CompositionOutputPreparation> PrepareAutomaticOutputAsync(ActiveSessionSnapshot session, CancellationToken cancellationToken)
        {
            return inner.PrepareAutomaticOutputAsync(session, cancellationToken);
        }
    }

    /// <summary>Delivery options cannot change primary size or automatic names; the aligned summary fits.</summary>
    [AvaloniaTheory]
    [InlineData(false, false, false, 1, 1)]
    [InlineData(true, false, false, 1, 1)]
    [InlineData(false, true, false, 1, 1)]
    [InlineData(true, true, false, 1, 1)]
    [InlineData(false, false, true, 1, 1)]
    [InlineData(true, false, true, 1, 1)]
    [InlineData(false, true, true, 1, 1)]
    [InlineData(true, true, true, 1, 1)]
    [InlineData(false, false, false, 3, 3, false, true)]
    [InlineData(true, false, false, 3, 3)]
    [InlineData(false, false, true, 3, 3)]
    [InlineData(true, false, true, 3, 3)]
    [InlineData(false, false, false, 1, 1, false, false, 0x97, 0xA6, false, "NT51929")]
    [InlineData(true, false, false, 1, 1, false, false, 0x97, 0xA6, false, "NT51929")]
    [InlineData(false, false, true, 1, 1, false, false, 0x97, 0xA6, false, "NT51929")]
    [InlineData(true, false, true, 1, 1, false, false, 0x97, 0xA6, false, "NT51929")]
    [InlineData(true, false, true, 1, 1, true)]
    [InlineData(true, false, false, 1, 1, false, false, 0xA3, 0xA4, true)]
    [InlineData(true, false, false, 1, 1, false, false, 0xA3, 0xF2, true)]
    [InlineData(true, false, false, 1, 1, false, false, 0xF1, 0xF2, true)]
    [InlineData(true, false, true, 1, 1, false, false, 0xF1, 0xF2, true)]
    public async Task ApprovedOutputConfirmationStates(bool bundle, bool additional, bool chineseDark, byte countA,
        byte countB, bool tallerCjkMetrics = false, bool oversizedTp = false, byte rawA = 0x97, byte rawB = 0xA6,
        bool customAlias = false, string icId = "NT51950")
    {
        ArgumentNullException.ThrowIfNull(icId);
        using TempWorkspace workspace = TempWorkspace.Create("output-confirmation-reference");
        string ic = additional ? "NT51932" : icId;
        (CompositionHostServices host, CompiledAuthoringSessionPreparation prepared) = await PrepareConfirmationSessionAsync(
            workspace, ic, additional, countA, countB, oversizedTp, rawA, rawB, customAlias);
        CompositionOutputBundleProposal proposal = await host.CompositionOutputNaming.PrepareBundleProposalAsync(prepared.Snapshot!, TestContext.Current.CancellationToken);
        ShellTextResources text = ShellTextResources.For(chineseDark ? ShellLanguage.ChineseTraditional : ShellLanguage.English);
        var vm = new OutputDeliveryConfirmationViewModel(host.CompositionOutputNaming, () => text);
        CompositionAdditionalDeliveryPlan delivery = Assert.Single(proposal.OutputPreparation.AdditionalDeliveries);
        vm.Open(new OutputDeliveryRequest(proposal, false,
            delivery, () => true, null, null, null, _ => Task.CompletedTask));
        Assert.Equal(proposal.DefaultBundleEnabled, vm.BundleEnabled);
        Assert.Equal(!additional, vm.BundleEnabled);
        Assert.True(vm.OffersAdditionalDelivery);
        Assert.False(vm.AdditionalDeliveryEnabled);
        Assert.Equal(delivery.SuggestedFileName, vm.AdditionalSuggestedFileName);
        Assert.Equal(proposal.FolderName, vm.BundleFolderName);
        vm.SetBundleEnabled(!vm.BundleEnabled);
        vm.CancelCommand.Execute(null);
        vm.Open(new OutputDeliveryRequest(proposal, false,
            delivery, () => true, null, null, null, _ => Task.CompletedTask));
        Assert.Equal(proposal.DefaultBundleEnabled, vm.BundleEnabled);
        string originalSize = vm.FlashOutputSize;
        vm.SetBundleEnabled(bundle);
        vm.SetAdditionalDeliveryEnabled(additional);
        vm.SetSourcesExpanded(bundle && !additional);
        vm.SetParentDirectory(workspace.Root);
        Assert.Equal(proposal.FolderName, vm.BundleFolderName);
        Assert.Equal(proposal.OutputPreparation.OutputName.FileName, vm.OutputFileName);
        Assert.Equal(originalSize, vm.FlashOutputSize);
        Assert.Equal(!additional, vm.HasTpFirmware);
        Assert.Equal(proposal.TpFirmwareFileName, vm.TpFirmwareFileName);
        Assert.Equal(additional || countA == 1 ? "512 KiB (524,288 bytes)" : "1 MiB (1,048,576 bytes)", vm.FlashOutputSize);
        Assert.Equal("AB Code", vm.ModeSummary);
        Assert.Equal(additional ? 2 : 3, vm.InputRows.Count);
        if (oversizedTp)
        {
            Assert.Contains("Cascade", vm.TargetSummary, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("2 IC", vm.TargetSummary, StringComparison.Ordinal);
            Assert.False(vm.HasInputWarnings);
            Assert.DoesNotContain(vm.InputRows, row => row.HasWarning);
            foreach (CompositionOutputInputSummary input in proposal.Confirmation!.Inputs.Where(input => input.BindingId is "tp-a-input" or "tp-b-input"))
            {
                Assert.Equal(new ByteRange(0, 0x37000), input.Inspection!.AcceptedSnapshotRange);
                Assert.Equal(new ByteRange(0x37000, 0x10), input.Inspection.IgnoredTrailingRange);
                Assert.False(input.Inspection.BlocksBuild);
            }
        }
        Assert.Equal(additional, vm.HasGeneratedInputs);
        Assert.All(vm.InputRows, row => Assert.NotEmpty(row.Sha256));
        if (additional)
        {
            Assert.Equal("256 KiB (262,144 bytes)", vm.AdditionalOutputSize);
            Assert.False(vm.HasEventBufferChecks);
        }
        else if (ic == "NT51950")
        {
            string expectedA = rawA == 0xA3 ? "0xA3 - Auto STLA v1" : rawA == 0xF1 ? "0xF1 - My_vendor" : "0x97 - Auto Desay";
            string expectedB = rawB == 0xA4 ? "0xA4 - Auto INX v7" : rawB == 0xF2 ? "0xF2 - My_vendor" : "0xA6 - Auto Desay Palminfo";
            string eventLabel = chineseDark ? "Event Buffer 格式" : "Event Buffer Format";
            Assert.Equal([new OutputConfirmationCheck("TP A", $"{eventLabel}: {expectedA}"),
                new OutputConfirmationCheck("TP B", $"{eventLabel}: {expectedB}")], vm.EventBufferChecks);
            Assert.Equal((chineseDark ? "預期 DP 大小" : "Expected DP size") + ": " +
                (countA == 1 ? "524,288 bytes" : "1,048,576 bytes"), Assert.Single(vm.ExpectedInputChecks).Value);
            Assert.Equal("DP AB Code", Assert.Single(vm.ExpectedInputChecks).Label);
            Assert.Equal(["DP AB Code", "TP A", "TP B"], vm.InputRows.Select(row => row.Role));
        }
        else
        {
            Assert.False(vm.HasEventBufferChecks);
            Assert.Equal(["DP AB Code", "TP A", "TP B"], vm.InputRows.Select(row => row.Role));
        }

        var modal = new OutputDeliveryConfirmationModal { DataContext = vm, IsOpen = true };
        var window = new Window
        {
            Width = 980,
            Height = 820,
            Content = modal,
            RequestedThemeVariant = chineseDark ? ThemeVariant.Dark : ThemeVariant.Light,
        };
        foreach (string path in new[] { "Styles/MainWindowStyles.axaml", "Styles/MainWindowButtonStyles.axaml", "Styles/MainWindowVisualStyles.axaml" })
        {
            var uri = new Uri($"avares://NvtFwCombiner.Presentation.Avalonia/{path}");
            window.Styles.Add(new StyleInclude(uri) { Source = uri });
        }
        try
        {
            window.Show();
            Grid tpFirmwareRow = Assert.IsType<Grid>(modal.FindControl<Grid>("TpFirmwareDeliveryRow"));
            // Bundle-only names TPFW in the delivery line; the file name row shows only in loose delivery.
            Assert.Equal(!additional && !bundle, tpFirmwareRow.IsEffectivelyVisible);
            Assert.Equal(bundle && !additional, vm.DeliveryDescription.Contains("+ TPFW +", StringComparison.Ordinal));
            Assert.Equal(proposal.TpFirmwareFileName,
                modal.FindControl<TextBlock>("TpFirmwareFileNameValue")!.Text);
            if (tallerCjkMetrics)
            {
                // Replay the CI fallback-font metric delta without depending on an installed CJK font.
                foreach (TextBlock block in Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(modal).OfType<TextBlock>()
                    .Where(block => block.IsEffectivelyVisible && block.FontSize != 12 &&
                        block.Text?.Any(character => character is >= '\u4E00' and <= '\u9FFF') == true))
                {
                    block.LineHeight = block.TextLayout.Height + 1;
                }
            }
            window.Measure(new Size(980, 820));
            window.Arrange(new Rect(0, 0, 980, 820));
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            CheckBox offer = modal.FindControl<CheckBox>("AdditionalToggle")!;
            Assert.True(offer.IsEffectivelyVisible);
            if (additional)
            {
                Assert.Equal(chineseDark ? "同時匯出純 A code" : "Also export A code only", offer.Content);
            }
            TextBlock target = modal.FindControl<TextBlock>("OutputTargetValue")!;
            TextBlock mode = modal.FindControl<TextBlock>("OutputModeValue")!;
            TextBlock flashMap = Assert.IsType<TextBlock>(modal.FindControl<TextBlock>("OutputFlashMapValue"));
            Assert.Equal("Common", flashMap.Text);
            double targetX = target.Bounds.X;
            Assert.Equal(targetX, flashMap.Bounds.X);
            Assert.True(flashMap.Bounds.Y >= mode.Bounds.Bottom);
            TextBlock size = modal.FindControl<TextBlock>("FlashOutputSizeValue")!;
            Assert.True(size.Bounds.Y >= flashMap.Bounds.Bottom);
            Assert.Equal(targetX, mode.Bounds.X);
            Assert.Equal(targetX, size.Bounds.X);
            Assert.Equal(vm.FlashOutputSize, size.Text);
            Border surface = modal.FindControl<Border>("BuildSettingsSurface")!;
            Assert.InRange(surface.Bounds.Width, 759, 761);
            Assert.True(surface.Bounds.Height <= 720);
            ScrollViewer viewport = modal.FindControl<ScrollViewer>("BuildSettingsViewport")!;
            if (bundle && !additional && ic == "NT51950")
            {
                Control files = Assert.IsType<ItemsControl>(modal.FindControl<ItemsControl>("SourceFilesList"));
                Control checks = Assert.IsType<Border>(modal.FindControl<Border>("SourceChecksPanel"));
                Assert.True(checks.IsVisible);
                ItemsControl eventRows = Assert.IsType<ItemsControl>(modal.FindControl<ItemsControl>("OutputEventBufferFormatChecks"));
                string eventLabel = chineseDark ? "Event Buffer 格式" : "Event Buffer Format";
                TextBlock[] eventValues = [.. Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(eventRows).OfType<TextBlock>()
                    .Where(block => block.Text?.StartsWith(eventLabel, StringComparison.Ordinal) == true)];
                Assert.Equal(2, eventValues.Length);
                Assert.Equal(vm.EventBufferChecks.Select(check => check.Value), eventValues.Select(block => block.Text));
                Point first = eventValues[0].TranslatePoint(default, modal)!.Value;
                Point second = eventValues[1].TranslatePoint(default, modal)!.Value;
                Assert.Equal(first.X, second.X);
                Assert.True(second.Y >= first.Y + eventValues[0].Bounds.Height);
                Assert.True(checks.TranslatePoint(default, modal)!.Value.Y >=
                    files.TranslatePoint(default, modal)!.Value.Y + files.Bounds.Height);
            }
            // The optional Vendor section is last and may need a scroll; everything above it must still fit.
            Control vendorSection = Assert.IsType<VendorOptionsSection>(modal.FindControl<VendorOptionsSection>("VendorSection"));
            Assert.Equal(vm.VendorOptions.IsVisible, vendorSection.IsEffectivelyVisible);
            double vendorHeight = 0;
            if (vendorSection.IsEffectivelyVisible)
            {
                vendorHeight = vendorSection.Bounds.Height;
                Assert.True(vendorSection.Bounds.Y >= modal.FindControl<Border>("DeliverySettingSection")!.Bounds.Bottom);
            }
            // The A-code-only offer adds one row. With the source checks also open, NT51950 may scroll by that row at most.
            bool offerOverOpenSources = bundle && !additional && ic == "NT51950";
            double allowedScroll = offerOverOpenSources ? offer.Bounds.Height + 8 : 0;
            Assert.True(viewport.Extent.Height - vendorHeight <= viewport.Viewport.Height + 1 + allowedScroll,
                $"The approved four states must show the complete destination panel: extent={viewport.Extent.Height}, vendor={vendorHeight}, viewport={viewport.Viewport.Height}, allowed scroll={allowedScroll}." +
                Environment.NewLine + string.Join(Environment.NewLine,
                    Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(modal).OfType<TextBlock>()
                        .Where(block => block.IsEffectivelyVisible)
                        .Select(block => $"text={block.Text}; bounds={block.Bounds}; desired={block.DesiredSize}; font={block.FontFamily}; size={block.FontSize}; lines={block.TextLayout.TextLines.Count}")));
            Assert.True(modal.FindControl<Button>("ConfirmButton")!.IsEffectivelyVisible);
            string? outputDirectory = Environment.GetEnvironmentVariable("NFC_VISUAL_OUTPUT_DIR");
            if (!string.IsNullOrWhiteSpace(outputDirectory))
            {
                _ = Directory.CreateDirectory(outputDirectory);
                using Avalonia.Media.Imaging.Bitmap? frame = window.GetLastRenderedFrame();
                Assert.NotNull(frame);
                frame.SavePng(Path.Combine(outputDirectory, $"output-confirmation-{(bundle ? "bundle" : "loose")}-{(additional ? "extra" : "single")}-{(chineseDark ? "dark-zh" : "light-en")}{(tallerCjkMetrics ? "-taller-cjk" : "")}{(countA > 1 ? "-cascade" : "")}{(ic == "NT51929" ? "-nt51929" : "")}{(customAlias ? $"-{rawA:X2}-{rawB:X2}" : "")}.png"));
            }
            if (offerOverOpenSources)
            {
                // The source list is closed when the dialog opens: that state must still fit with the offer.
                vm.SetSourcesExpanded(false);
                Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
                window.UpdateLayout();
                double closedVendorHeight = vendorSection.IsEffectivelyVisible ? vendorSection.Bounds.Height : 0;
                Assert.True(viewport.Extent.Height - closedVendorHeight <= viewport.Viewport.Height + 1,
                    $"The offer must fit with the source list closed: extent={viewport.Extent.Height}, vendor={closedVendorHeight}, viewport={viewport.Viewport.Height}.");
            }
        }
        finally { window.Close(); }
    }
}
