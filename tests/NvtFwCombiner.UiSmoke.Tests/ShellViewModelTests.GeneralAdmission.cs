using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;
using Avalonia.Headless.XUnit;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class GeneralWorkflowTests
{
    /// <summary>Close keeps a noncancelled General preparation in its bounded work drain.</summary>
    [AvaloniaFact]
    public async Task WindowCloseDrainsGeneralMergePreparationBeforeSealing()
    {
        using var workspace = TempWorkspace.Create("w6a-general-close-drain");
        DelayedGeneralAuthoring? delayedAuthoring = null;
        PresentationHostServices services = PresentationTestHost.CreateServices("0.10.5", inner =>
            delayedAuthoring = new DelayedGeneralAuthoring(inner));
        using var window = new MainWindow(
            UiLaunchOptions.Empty, StartupTraceSession.Disabled, services, ShellPreferenceSnapshot.Default);
        try
        {
            window.Show();
            await ReportControlTestHost.AwaitHistoryReadyAsync(window);
            MainWindowViewModel viewModel = Assert.IsType<MainWindowViewModel>(window.DataContext);
            viewModel.ShowMergeCommand.Execute(null);
            viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
            viewModel.Merge.GeneralMergeOutputLength = "0x20";
            GeneralMergeMappingViewModel mapping = Assert.Single(viewModel.Merge.GeneralMergeMappings);
            await viewModel.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
                workspace.Write("input.bin", [0x10, 0x11, 0x12, 0x13]),
                TestContext.Current.CancellationToken);
            mapping.Length = "0x4";
            await delayedAuthoring!.FirstPreparationStarted.WaitAsync(
                TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            var neverExpires = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            window.CloseDeadlineFactory = _ => neverExpires.Task;
            window.RequestStableLauncherRestart();
            window.Close();
            Assert.Equal(WindowClosePhase.Draining, window.ClosePhase);
            Assert.False(window.CloseAttempt.IsCompleted);
            delayedAuthoring.ReleaseFirstPreparation();
            await window.CloseAttempt.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        }
        finally
        {
            delayedAuthoring?.ReleaseFirstPreparation();
        }
    }

    /// <summary>A completed Customized Merge preparation waits for resume or final revocation.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GeneralMergePreparationWaitsForWindowDecision(bool finalClose)
    {
        using var workspace = TempWorkspace.Create("w6a-customized-merge-publication");
        DelayedGeneralAuthoring? delayedAuthoring = null;
        using var uiThread = new UiThreadTestContext();
        try
        {
            await uiThread.InvokeAsync(async () =>
            {
                MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel(inner =>
                    delayedAuthoring = new DelayedGeneralAuthoring(inner));
                viewModel.ShowMergeCommand.Execute(null);
                viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
                viewModel.Merge.GeneralMergeOutputLength = "0x20";
                GeneralMergeMappingViewModel mapping = Assert.Single(viewModel.Merge.GeneralMergeMappings);
                await viewModel.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
                    workspace.Write("input.bin", [0x10, 0x11, 0x12, 0x13]),
                    TestContext.Current.CancellationToken);
                var lease = new WindowPublicationLease();
                viewModel.Merge.WindowPublication = lease;
                mapping.Length = "0x4";
                await delayedAuthoring!.FirstPreparationStarted.WaitAsync(
                    TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                lease.Suspend();
                delayedAuthoring.ReleaseFirstPreparation();
                await delayedAuthoring.FirstPreparationCompleted.WaitAsync(
                    TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                await Task.Yield();
                Assert.False(viewModel.Merge.Inspection.ActiveTask.IsCompleted);
                Assert.False(viewModel.Merge.PreviewMergeCommand.CanExecute(null));
                if (finalClose)
                {
                    lease.Revoke();
                }
                else
                {
                    lease.Resume();
                }
                await viewModel.Merge.Inspection.ActiveTask.WaitAsync(
                    TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                Assert.Equal(!finalClose, viewModel.Merge.PreviewMergeCommand.CanExecute(null));
            });
        }
        finally
        {
            delayedAuthoring?.ReleaseFirstPreparation();
        }
    }

    /// <summary>The editor shows the size and fill of the one initializer Application returns.</summary>
    [Fact]
    public void GeneralMergeEditorDefaultsComeFromApplicationInitializer()
    {
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel(static inner =>
            new DelayedGeneralAuthoring(inner)
            {
                DefaultOutputInitializer = new GeneralMergeOutputInitializer(0x200, 0x05),
            });

        viewModel.ShowMergeCommand.Execute(null);
        viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;

        Assert.Equal("0x200", viewModel.Merge.GeneralMergeOutputLength);
        Assert.Equal("0x05", viewModel.Merge.GeneralMergeOutputFillByte);
    }

    /// <summary>A superseded Customized Merge result cannot publish stale readiness on lease resume.</summary>
    [Fact]
    public async Task GeneralMergePreparationSupersededWhileSuspendedKeepsNewBlocker()
    {
        using var workspace = TempWorkspace.Create("w6a-customized-merge-supersede");
        DelayedGeneralAuthoring? delayedAuthoring = null;
        using var uiThread = new UiThreadTestContext();
        try
        {
            await uiThread.InvokeAsync(async () =>
            {
                MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel(inner =>
                    delayedAuthoring = new DelayedGeneralAuthoring(inner));
                viewModel.ShowMergeCommand.Execute(null);
                viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
                viewModel.Merge.GeneralMergeOutputLength = "0x20";
                GeneralMergeMappingViewModel mapping = Assert.Single(viewModel.Merge.GeneralMergeMappings);
                await viewModel.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
                    workspace.Write("input.bin", [0x10, 0x11, 0x12, 0x13]),
                    TestContext.Current.CancellationToken);
                var lease = new WindowPublicationLease();
                viewModel.Merge.WindowPublication = lease;
                mapping.Length = "0x4";
                await delayedAuthoring!.FirstPreparationStarted.WaitAsync(
                    TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                lease.Suspend();
                Task stale = viewModel.Merge.Inspection.ActiveTask;
                delayedAuthoring.ReleaseFirstPreparation();
                await delayedAuthoring.FirstPreparationCompleted.WaitAsync(
                    TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                Assert.False(stale.IsCompleted);
                mapping.Length = "0x10";
                Task current = viewModel.Merge.Inspection.ActiveTask;
                Assert.NotSame(stale, current);
                bool staleReadinessPublished = false;
                viewModel.Merge.PreviewMergeCommand.CanExecuteChanged += (_, _) =>
                    staleReadinessPublished |= viewModel.Merge.PreviewMergeCommand.CanExecute(null);
                lease.Resume();
                await current.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                await stale.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                Assert.False(viewModel.Merge.PreviewMergeCommand.CanExecute(null));
                Assert.False(staleReadinessPublished);
                Assert.Equal("0x10", mapping.Length);
            });
        }
        finally
        {
            delayedAuthoring?.ReleaseFirstPreparation();
        }
    }

    /// <summary>Customized Merge command state and Memory Layout consume the same canonical admission result.</summary>
    [Fact]
    public async Task GeneralMergeCanonicalAdmissionBlocksInvalidAndOverlappingMappings()
    {
        using var workspace = TempWorkspace.Create("nvt-fw-combiner-ui-customized-merge-admission");
        string firstPath = workspace.Write("first.bin", [0x10, 0x11, 0x12, 0x13]);
        string secondPath = workspace.Write("second.bin", [0x20, 0x21, 0x22, 0x23]);
        DelayedGeneralAuthoring? delayedAuthoring = null;
        using var uiThread = new UiThreadTestContext();
        try
        {
            await uiThread.InvokeAsync(async () =>
            {
                MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel(inner =>
                    delayedAuthoring = new DelayedGeneralAuthoring(inner));
                viewModel.ShowMergeCommand.Execute(null);
                viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
                viewModel.Merge.GeneralMergeOutputLength = "0x20";

                GeneralMergeMappingViewModel first = Assert.Single(viewModel.Merge.GeneralMergeMappings);
                await viewModel.WorkflowSession.SetSlotFileAsync(
                    first.MappingId,
                    firstPath,
                    TestContext.Current.CancellationToken);
                Assert.False(viewModel.Merge.PreviewMergeCommand.CanExecute(null));

                var publicationThreads = new List<int>();
                first.PropertyChanged += (_, args) =>
                {
                    if (args.PropertyName == nameof(GeneralMergeMappingViewModel.AcceptedFileStamp) &&
                        first.AcceptedFileStamp is not null)
                    {
                        publicationThreads.Add(Environment.CurrentManagedThreadId);
                    }
                };
                first.Length = "0x4";
                await delayedAuthoring!.FirstPreparationStarted.WaitAsync(
                    TimeSpan.FromSeconds(5),
                    TestContext.Current.CancellationToken);
                first.Length = "0x04";
                delayedAuthoring.ReleaseFirstPreparation();
                await viewModel.Merge.Inspection.ActiveTask.WaitAsync(
                    TimeSpan.FromSeconds(5),
                    TestContext.Current.CancellationToken);
                Assert.True(viewModel.Merge.PreviewMergeCommand.CanExecute(null));
                AssertInspectionTerminal(viewModel.Merge.Inspection);
                Assert.NotEmpty(publicationThreads);
                Assert.All(publicationThreads, threadId => Assert.Equal(uiThread.ThreadId, threadId));

                viewModel.Merge.AddGeneralMergeMappingCommand.Execute(null);
                GeneralMergeMappingViewModel second = viewModel.Merge.GeneralMergeMappings[1];
                second.TargetStartAddress = "0x2";
                second.Length = "0x4";
                await viewModel.WorkflowSession.SetSlotFileAsync(
                    second.MappingId,
                    secondPath,
                    TestContext.Current.CancellationToken);
                await viewModel.Merge.Inspection.ActiveTask;

                Assert.False(viewModel.Merge.PreviewMergeCommand.CanExecute(null));
                OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(viewModel.Merge.OutputLayout.Current.Panel);
                OutputLayoutNodeViewModel firstNode = Assert.Single(panel.Nodes, node => node.Node.SourceSlotId == first.MappingId);
                OutputLayoutNodeViewModel secondNode = Assert.Single(panel.Nodes, node => node.Node.SourceSlotId == second.MappingId);
                Assert.Equal("Source 1 · first.bin", firstNode.DisplayName);
                Assert.Equal("Source 2 · second.bin", secondNode.DisplayName);
                Assert.Contains(new MemoryRegionFact("With", secondNode.DisplayName), firstNode.Problems);
                Assert.Contains(new MemoryRegionFact("With", firstNode.DisplayName), secondNode.Problems);
                Assert.All<OutputLayoutNodeViewModel>([firstNode, secondNode], node =>
                {
                    Assert.True(node.HasProblem);
                    Assert.Contains(new MemoryRegionFact("Overlap", "0x00002–0x00003 · 2 B"), node.Problems);
                });
            });
        }
        finally
        {
            delayedAuthoring?.ReleaseFirstPreparation();
        }
    }

    /// <summary>An inspection that finishes after the only source was removed cannot bring the file back.</summary>
    [Fact]
    public async Task RemovingTheOnlyGeneralMergeSourceOutlivesALateInspection()
    {
        using var workspace = TempWorkspace.Create("customized-merge-late-inspection");
        string path = workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]);
        DelayedGeneralAuthoring? delayedAuthoring = null;
        using var uiThread = new UiThreadTestContext();
        try
        {
            await uiThread.InvokeAsync(async () =>
            {
                MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel(inner =>
                    delayedAuthoring = new DelayedGeneralAuthoring(inner, ignoreCancellation: true));
                viewModel.ShowMergeCommand.Execute(null);
                viewModel.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
                viewModel.Merge.GeneralMergeOutputLength = "0x20";
                GeneralMergeMappingViewModel row = Assert.Single(viewModel.Merge.GeneralMergeMappings);
                await viewModel.WorkflowSession.SetSlotFileAsync(
                    row.MappingId, path, TestContext.Current.CancellationToken);
                row.Length = "0x4";
                await delayedAuthoring!.FirstPreparationStarted.WaitAsync(
                    TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                Task late = viewModel.Merge.Inspection.ActiveTask;

                viewModel.WorkflowSession.RemoveGeneralMappingRow(row);
                delayedAuthoring.ReleaseFirstPreparation();
                await delayedAuthoring.FirstPreparationCompleted.WaitAsync(
                    TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                await late.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
                // A language change redraws the output layout from the accepted session alone.
                viewModel.SelectedLanguage = "Traditional Chinese";

                Assert.False(row.HasFile);
                Assert.Null(viewModel.Merge.OutputLayout.Current.Layout);
            });
        }
        finally
        {
            delayedAuthoring?.ReleaseFirstPreparation();
        }
    }

    private sealed class DelayedGeneralAuthoring(
        IGeneralAuthoring inner,
        bool ignoreCancellation = false) : IGeneralAuthoring
    {
        private readonly TaskCompletionSource _firstPreparationStarted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _releaseFirstPreparation =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _firstPreparationCompleted =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _preparationCount;

        internal bool DelayMergePreparation { get; set; } = true;

        internal GeneralMergeOutputInitializer? DefaultOutputInitializer { get; init; }

        internal Task FirstPreparationStarted => _firstPreparationStarted.Task;
        internal Task FirstPreparationCompleted => _firstPreparationCompleted.Task;
        public GeneralMergeDraftPreparation PrepareMergeDraft(
            string? outputLength,
            string? outputFillByte,
            IReadOnlyList<AuthoringMappingState> states)
        {
            return inner.PrepareMergeDraft(outputLength, outputFillByte, states);
        }

        public GeneralAuthoringAdmissionResult GetMergeAdmission(
            string icId,
            GeneralMergeDraftState draft)
        {
            return inner.GetMergeAdmission(icId, draft);
        }

        public GeneralMergeOutputInitializer GetDefaultOutputInitializer(string icId)
        {
            return DefaultOutputInitializer ?? inner.GetDefaultOutputInitializer(icId);
        }

        public string GetDefaultOutputFillByte(string icId)
        {
            return inner.GetDefaultOutputFillByte(icId);
        }

        public async ValueTask<GeneralAuthoringSessionPreparation> PrepareMergeSessionAsync(
            AuthoringSessionState session,
            string icId,
            GeneralMergeDraftState draft,
            CancellationToken cancellationToken,
            IProgress<AuthoringInspectionProgress>? progress = null)
        {
            // Ignoring cancellation stands for an inspection already past its last cancellation
            // check and progress report.
            CancellationToken token = ignoreCancellation ? CancellationToken.None : cancellationToken;
            progress = ignoreCancellation ? null : progress;
            if (DelayMergePreparation && Interlocked.Increment(ref _preparationCount) == 1)
            {
                _firstPreparationStarted.SetResult();
                await _releaseFirstPreparation.Task.WaitAsync(token).ConfigureAwait(false);
            }

            GeneralAuthoringSessionPreparation prepared = await inner.PrepareMergeSessionAsync(
                session,
                icId,
                draft,
                token,
                progress).ConfigureAwait(false);
            _ = _firstPreparationCompleted.TrySetResult();
            return prepared;
        }

        internal void ReleaseFirstPreparation()
        {
            _ = _releaseFirstPreparation.TrySetResult();
        }
    }
}
