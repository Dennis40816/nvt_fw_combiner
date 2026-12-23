using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Bootstrap;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class ShellNavigationSystemTests
{
    /// <summary>A newer ready CtrlRAM context cannot authorize a proposal prepared from an older exact session.</summary>
    [Fact]
    public async Task ReplaceOutputPreparationRejectsOlderExactSessionAfterReadyContextChanges()
    {
        using var golden = StandardMergeGoldenManifest.Load();
        using var workspace = TempWorkspace.Create("ui-replace-exact-session-refusal");
        byte[] baseBytes = golden.ReadExpectedOutput(golden.CaseByIc("51926", "nt51926-gen-flash"));
        CompositionHostServices host = await BuiltInFirmwareComparisonTestSupport.CreateHostAsync(TestContext.Current.CancellationToken);
        HeldOutputPreparation naming = new(host.CompositionOutputNaming);
        MainWindowViewModel viewModel = CreateCtrlRamVersionReadyViewModel(baseBytes, workspace,
            PresentationTestHost.CreateServices("test", host, static authoring => authoring, outputNaming: naming));
        CompositionRunContext original = viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode, build: true);
        ActiveSessionSnapshot older = Assert.IsType<ActiveSessionSnapshot>(original.AcceptedSession);
        Assert.True(original.IsPublicationCurrent);
        FirmwareSlotViewModel slot = viewModel.Replace.ReplaceSlots.Single(candidate =>
            candidate.Title.Contains("VN CtrlRAM", StringComparison.Ordinal));
        string newerPath = workspace.Write("newer-vn-ctrlram.bin", File.ReadAllBytes(slot.FilePath!));
        Task<bool> preparing = PrepareCtrlRamSuccessorAsync(viewModel);
        _ = await naming.Entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        viewModel.SetSlotFile(slot.SlotId, newerPath);
        Assert.True(viewModel.Replace.CanBuildReplace, viewModel.Replace.ReplaceReadinessStatus);
        CompositionRunContext current = viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode, build: true);
        ActiveSessionSnapshot newer = Assert.IsType<ActiveSessionSnapshot>(current.AcceptedSession);
        Assert.NotSame(older, newer);
        Assert.False(original.IsPublicationCurrent);
        Assert.True(current.IsPublicationCurrent);
        var retained = new UiRunResultViewModel("Current result", "retained", "No output", false);
        viewModel.RunSession.PublishRunResult(current.Owner, retained);
        naming.Release.SetResult();

        Assert.False(await preparing.WaitAsync(TestContext.Current.CancellationToken));

        Assert.False(viewModel.OutputDelivery.IsOpen);
        Assert.Same(retained, current.Owner.LastRunResult);
        Assert.False(viewModel.Reports.HasReportHistory);
        Assert.Same(newer, viewModel.Replace.CaptureRunContext(viewModel.Replace.SelectedReplaceMode, build: true).AcceptedSession);
        Assert.True(await PrepareCtrlRamSuccessorAsync(viewModel));
        Assert.True(viewModel.OutputDelivery.IsOpen);
        Assert.Same(retained, current.Owner.LastRunResult);
    }

    /// <summary>An external Config edit after input acceptance must refuse Build without escaping the UI event.</summary>
    [Fact]
    public async Task InvalidatedAbConfigurationBlocksOutputConfirmationWithoutThrowing()
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-ab-preparation-refusal");
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        MainWindowViewModel viewModel = await CreateLoadedFormatAbViewModelAsync(workspace, host);
        _ = workspace.Write("format.json", "invalid"u8.ToArray());

        await viewModel.Merge.BuildMergeCommand.ExecuteAsync(null);

        Assert.False(viewModel.OutputDelivery.IsOpen);
        Assert.False(viewModel.RunSession.LastRunResult.Succeeded);
        Assert.Equal("Build blocked", viewModel.RunSession.LastRunResult.Title);
        Assert.Equal("No output", viewModel.RunSession.LastRunResult.Output);
        Assert.Equal("AB_FORMAT_CONFIGURATION_INVALID: Save a valid Event Buffer Format configuration for this scope.",
            viewModel.RunSession.LastRunResult.Detail);
        Assert.False(viewModel.Merge.Actions.CanOpenBuildSettings);
        Assert.False(viewModel.Merge.BuildAvailability.IsAvailable);
        Assert.False(viewModel.Merge.BuildMergeCommand.CanExecute(null));
        Assert.False(viewModel.RunSession.IsRunInProgress);
    }

    /// <summary>A refused build does not leave the earlier "Build completed" notice on screen.</summary>
    [Fact]
    public async Task RefusedOutputPreparationClosesTheEarlierBuildNotice()
    {
        using TempWorkspace workspace = TempWorkspace.Create("build-notice-refused");
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        MainWindowViewModel viewModel = await CreateLoadedFormatAbViewModelAsync(workspace, host);
        Assert.True(viewModel.TryShowBuildCompleted(
            BuildOutcomeTests.CreateRunResult(succeeded: true, workspace.PathFor("merged.bin")), build: true));
        Assert.True(BuildOutcomeTests.HasCompletionToast(viewModel));
        _ = workspace.Write("format.json", "invalid"u8.ToArray());

        await viewModel.Merge.RequestBuildOutputDeliveryAsync();

        Assert.Equal("Build blocked", viewModel.RunSession.LastRunResult.Title);
        Assert.Equal(workspace.PathFor("merged.bin"), viewModel.BuildResult.LatestCommittedOutputPath);
    }

    /// <summary>A stale refusal cannot replace the current result or disturb a newer confirmation.</summary>
    [Theory]
    [InlineData("cancel")]
    [InlineData("reopen")]
    [InlineData("session")]
    [InlineData("mode")]
    [InlineData("page")]
    public async Task DelayedOutputPreparationRefusalPreservesCurrentOwnership(string change)
    {
        using TempWorkspace workspace = TempWorkspace.Create("ui-ab-stale-preparation");
        CompositionHostServices host = CompositionHostServices.Create(new ExternalProcessorEnvironmentLoader(),
            loadPolicy: null, localStateDirectory: IsolatedLocalState.CreateDirectory(), configurationPath: workspace.PathFor("format.json"));
        var naming = new HeldOutputPreparation(host.CompositionOutputNaming);
        MainWindowViewModel viewModel = await CreateLoadedFormatAbViewModelAsync(workspace, host, outputNaming: naming);
        Task preparing = viewModel.Merge.RequestBuildOutputDeliveryAsync();
        ActiveSessionSnapshot session = await naming.Entered.Task.WaitAsync(TestContext.Current.CancellationToken);
        CompositionOutputBundleProposal proposal = (await host.CompositionOutputNaming.PrepareBundleProposalAsync(session, TestContext.Current.CancellationToken)).Proposal!;
        var currentResult = new UiRunResultViewModel("Current", "Current result", "No output", succeeded: false);
        int executions = 0;
        if (change == "cancel") { viewModel.OutputDelivery.CancelCommand.Execute(null); }
        if (change == "reopen")
        {
            viewModel.OutputDelivery.Open(new OutputDeliveryRequest(proposal, false, null, () => true, null, null, null,
                _ => { executions++; return Task.CompletedTask; }));
        }
        if (change == "session") { viewModel.WorkflowSession.SelectedIc = "NT51932"; }
        if (change == "mode") { viewModel.Merge.SelectedMergeMode = NvtFwCombiner.Domain.Composition.ExperienceIds.StandardMerge; }
        if (change == "page")
        {
            viewModel.ShowReplaceCommand.Execute(null);
            viewModel.Navigation.ConfirmNavigationAndClearCommand.Execute(null);
            Assert.Equal(ShellPage.Replace, viewModel.SelectedPage);
        }
        WorkflowRunState owner = change == "page" ? viewModel.Replace.RunState : viewModel.Merge.RunState;
        viewModel.RunSession.PublishRunResult(owner, currentResult);
        _ = workspace.Write("format.json", "invalid"u8.ToArray());
        naming.Release.SetResult();
        await preparing;
        Assert.Same(currentResult, viewModel.RunSession.LastRunResult);
        Assert.Equal(change == "reopen", viewModel.OutputDelivery.IsOpen);
        Assert.Equal(0, executions);
        Assert.False(viewModel.RunSession.IsRunInProgress);
    }

    internal sealed class HeldOutputPreparation(ICompositionOutputNaming inner) : ICompositionOutputNaming
    {
        /// <summary>Holds snapshot-aware preparation, which Merge uses once it has published issues.</summary>
        public async ValueTask<(CompositionOutputBundleProposal? Proposal, CompositionRefusal? Refusal)> PrepareBundleProposalAsync(
            ActiveSessionSnapshot acceptedSession, CompositionOutputPreparation outputPreparation,
            CompositionIssueSnapshot issues, CancellationToken cancellationToken)
        {
            _ = Entered.TrySetResult(acceptedSession);
            await Release.Task.WaitAsync(cancellationToken);
            return await inner.PrepareBundleProposalAsync(acceptedSession, outputPreparation, issues, cancellationToken);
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

        internal TaskCompletionSource<ActiveSessionSnapshot> Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public async ValueTask<(CompositionOutputBundleProposal? Proposal, CompositionRefusal? Refusal)> PrepareBundleProposalAsync(ActiveSessionSnapshot session, CancellationToken cancellationToken, CtrlRamFirmwareVersionDraftState? edit = null)
        {
            _ = Entered.TrySetResult(session);
            await Release.Task.WaitAsync(cancellationToken);
            return await inner.PrepareBundleProposalAsync(session, cancellationToken, edit);
        }
        public ValueTask<bool> IsProposalCurrentAsync(CompositionOutputBundleProposal proposal, CancellationToken cancellationToken)
        {
            return inner.IsProposalCurrentAsync(proposal, cancellationToken);
        }
        public CompositionOutputPreparation ResolveAcceptedOutput(ActiveSessionSnapshot session, CtrlRamFirmwareVersionDraftState? edit = null)
        {
            return inner.ResolveAcceptedOutput(session, edit);
        }
        public (CompositionOutputBundleProposal? Proposal, CompositionRefusal? Refusal) ResolveAcceptedBundleProposal(ActiveSessionSnapshot session, CtrlRamFirmwareVersionDraftState? edit = null)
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
}
