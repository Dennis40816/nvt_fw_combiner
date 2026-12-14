using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises file reselection through the firmware card's Browse and Drop events.</summary>
[Collection(UiAvaloniaRuntimeCollection.Name)]
public sealed class FirmwareSlotReselectionTests
{
    /// <summary>Equal-length rewrites replace the inspected TP version and block or restore Standard Merge.</summary>
    [AvaloniaFact]
    public async Task StandardMergeBrowseAndDropReinspectSamePath()
    {
        using var workspace = TempWorkspace.Create("standard-tp-reselection");
        MainWindowViewModel shell = await CreateMergeAsync(workspace, ExperienceIds.StandardMerge);
        FirmwareSlotViewModel tp = shell.Merge.MergeTpSlot;
        byte[] first = CreateUiAbTpImage(0x81, 0, 1, 4, 1, 0x5102);
        string path = workspace.Write("tp.bin", first);
        await using var card = new SlotCardHost(shell, tp, () => Task.FromResult<string?>(path));

        await card.BrowseAsync();
        AssertSelection(tp, path, first, "T81-00");
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);

        byte[] invalid = CreateUiAbTpImage(0x82, 3, 1, 4, 1, 0x5102);
        invalid[UiTpBackupStart + FirmwareConfigLayout.ChipNumberOffset] = 0;
        File.WriteAllBytes(path, invalid);
        await card.BrowseAsync();
        AssertSelection(tp, path, invalid, "T82-03");
        Assert.Equal(InputArtifactInspectionIssueCodes.TpChipCountRequired,
            tp.CurrentInspectionProjection?.InputSlotStatus?.InspectionIssueCode);
        Assert.True(tp.BlocksBuild);
        Assert.False(shell.Merge.CanBuildMerge);

        byte[] corrected = CreateUiAbTpImage(0x83, 1, 1, 4, 1, 0x5102);
        File.WriteAllBytes(path, corrected);
        await card.DropAsync(path);
        AssertSelection(tp, path, corrected, "T83-01");
        Assert.False(tp.BlocksBuild);
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
    }

    /// <summary>Each TPA selection refreshes both bank-specific facts and stamps while TPB remains linked.</summary>
    [AvaloniaFact]
    public async Task AbSameTpBrowseAndDropRefreshBothSlotsAtSamePath()
    {
        using var workspace = TempWorkspace.Create("ab-linked-tp-reselection");
        MainWindowViewModel shell = await CreateMergeAsync(workspace, ExperienceIds.AbMerge);
        await shell.Merge.ToggleAbSameTpCommand.ExecuteAsync(null);
        FirmwareSlotViewModel tpA = shell.Merge.AbMergeSlotsByAddressSpace[CompositionAddressSpaceIds.TpAInput];
        FirmwareSlotViewModel tpB = shell.Merge.AbMergeSlotsByAddressSpace[CompositionAddressSpaceIds.TpBInput];
        byte[] first = CreateUiAbTpImage(0x81, 0, 1, 4, 1, 0x5102);
        string path = workspace.Write("shared.bin", first);
        await using var card = new SlotCardHost(shell, tpA, () => Task.FromResult<string?>(path));

        await card.BrowseAsync();
        AssertLinked(first, "T81-00");

        byte[] browsed = CreateUiAbTpImage(0x82, 3, 1, 4, 1, 0x5102);
        File.WriteAllBytes(path, browsed);
        await card.BrowseAsync();
        AssertLinked(browsed, "T82-03");

        byte[] dropped = CreateUiAbTpImage(0x83, 1, 1, 4, 1, 0x5102);
        File.WriteAllBytes(path, dropped);
        await card.DropAsync(path);
        AssertLinked(dropped, "T83-01");

        void AssertLinked(byte[] bytes, string version)
        {
            Assert.True(shell.Merge.UseSameTpForAbMerge);
            Assert.False(tpB.CanSelectFile);
            AssertSelection(tpA, path, bytes, version, "TPA Version");
            AssertSelection(tpB, path, bytes, version, "TPB Version");
            Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
        }
    }

    /// <summary>CtrlRAM shows the new Base version even at an unsupported length and recovers on Drop.</summary>
    [AvaloniaFact]
    public async Task CtrlRamBrowseAndDropReinspectSameBasePath()
    {
        using var workspace = TempWorkspace.Create("ctrlram-base-reselection");
        MainWindowViewModel shell = await PresentationTestHost.CreateViewModelAsync(TestContext.Current.CancellationToken);
        shell.WorkflowSession.SelectedIc = "NT51950";
        shell.WorkflowSession.SelectedNumber = "single";
        OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        FirmwareSlotViewModel baseSlot = shell.Replace.ReplaceBaseSlot;
        byte[] first = CreateUiAbTpImage(0x42, 0, 2, 0, 0, 0x1234);
        string path = workspace.Write("base.bin", first);
        await using var card = new SlotCardHost(shell, baseSlot, () => Task.FromResult<string?>(path));

        await card.BrowseAsync();
        AssertSelection(baseSlot, path, first, "T42-00");
        await shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf",
            workspace.Write("nf.bin", CreateHexPattern(0x2A10)), TestContext.Current.CancellationToken);
        Assert.True(shell.Replace.CanBuildReplace, shell.Replace.ReplaceReadinessStatus);

        byte[] invalid = CreateUiAbTpImage(0x43, 1, 2, 0, 0, 0x1234)[..0x37001];
        File.WriteAllBytes(path, invalid);
        await card.BrowseAsync();
        AssertSelection(baseSlot, path, invalid, "T43-01");
        Assert.Contains(baseSlot.CurrentInspectionProjection!.AuthoringCompilationFindings,
            finding => finding.Identity.IssueCode == CompositionIssueCodes.InputAddressSpaceLengthMismatch);
        Assert.True(baseSlot.BlocksBuild);
        Assert.False(shell.Replace.CanBuildReplace);

        byte[] corrected = CreateUiAbTpImage(0x44, 2, 2, 0, 0, 0x1234);
        File.WriteAllBytes(path, corrected);
        await card.DropAsync(path);
        AssertSelection(baseSlot, path, corrected, "T44-02");
        Assert.False(baseSlot.BlocksBuild);
        Assert.True(shell.Replace.CanBuildReplace, shell.Replace.ReplaceReadinessStatus);
    }

    /// <summary>Dropping a rewritten source on its Customized card accepts the new bytes at the same path.</summary>
    [AvaloniaFact]
    public async Task CustomizedMergeDropReinspectsSameSourcePath()
    {
        using var workspace = TempWorkspace.Create("customized-source-reselection");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel mapping = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
            candidate => candidate.IsEffectivelyVisible && ReferenceEquals(candidate.DataContext, mapping));
        string path = Assert.IsType<string>(mapping.FilePath);
        Assert.Equal(FileStamp.FromBytes(File.ReadAllBytes(path)), mapping.AcceptedFileStamp);

        byte[] changed = [0x30, 0x31, 0x32, 0x33];
        File.WriteAllBytes(path, changed);
        await FirmwareDropProcessSmokeTests.RaiseDropAsync(host.Window, card, path);
        await host.SettleAsync();

        Assert.Equal(path, mapping.FilePath);
        Assert.Equal(FileStamp.FromBytes(changed), mapping.AcceptedFileStamp);
        Assert.Null(mapping.InspectionIssue);
    }

    /// <summary>An older picker returning after a Drop cannot replace the dropped file or restart inspection.</summary>
    [AvaloniaFact]
    public async Task LateBrowsePreservesNewerDropOnSameSlot()
    {
        using var workspace = TempWorkspace.Create("late-browse-after-drop");
        MainWindowViewModel shell = await CreateMergeAsync(workspace, ExperienceIds.StandardMerge);
        FirmwareSlotViewModel tp = shell.Merge.MergeTpSlot;
        string older = workspace.Write("older.bin", CreateUiAbTpImage(0x81, 0, 1, 4, 1, 0x5102));
        byte[] dropped = CreateUiAbTpImage(0x82, 3, 1, 4, 1, 0x5102);
        string newer = workspace.Write("newer.bin", dropped);
        var picker = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        bool opened = false;
        await using var card = new SlotCardHost(shell, tp, () =>
        {
            opened = true;
            return picker.Task;
        });

        Task accepted;
        try
        {
            card.StartBrowse();
            Assert.True(opened);
            await card.DropAsync(newer);
            AssertSelection(tp, newer, dropped, "T82-03");
            accepted = shell.Merge.Inspection.ActiveTask;
        }
        finally
        {
            picker.SetResult(older);
            await Dispatcher.UIThread.InvokeAsync(static () => { }, DispatcherPriority.Background);
        }

        Assert.Same(accepted, shell.Merge.Inspection.ActiveTask);
        AssertSelection(tp, newer, dropped, "T82-03");
        Assert.True(shell.Merge.CanBuildMerge, shell.Merge.MergeReadinessStatus);
    }

    private static async Task<MainWindowViewModel> CreateMergeAsync(TempWorkspace workspace, string mode)
    {
        MainWindowViewModel shell = await Task.Run(
            () => PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace), TestContext.Current.CancellationToken);
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51929";
        shell.Merge.SelectedMergeMode = mode;
        bool ab = mode == ExperienceIds.AbMerge;
        await shell.WorkflowSession.SetSlotFileAsync(ab ? CompositionAddressSpaceIds.DpAbInput : CompositionSlotIds.MergeDp,
            workspace.Write("dp.bin", new byte[ab ? 0x80000 : 0x6000]), TestContext.Current.CancellationToken);
        return shell;
    }

    private static void AssertSelection(FirmwareSlotViewModel slot, string path, byte[] bytes, string version,
        string label = "TP Version")
    {
        Assert.Equal(path, slot.FilePath);
        Assert.Equal(FileStamp.FromBytes(bytes), slot.CurrentInspectionProjection?.FileStamp);
        Assert.Equal(version, Assert.Single(slot.FirmwareFacts, fact => fact.Label == label).Value);
    }

    private sealed class SlotCardHost : IAsyncDisposable
    {
        private readonly Window _window;
        private readonly FirmwareSlotCard _card;
        private readonly WorkflowInspectionLifecycle _inspection;

        internal SlotCardHost(MainWindowViewModel shell, FirmwareSlotViewModel slot, Func<Task<string?>> pick)
        {
            _inspection = shell.IsReplaceVisible ? shell.Replace.Inspection : shell.Merge.Inspection;
            _card = new FirmwareSlotCard
            {
                DataContext = slot,
                BrowseLabel = shell.Text.BrowseLabel,
                PickFirmwareFileAsync = (_, _) => pick(),
            };
            _window = new Window { DataContext = shell, Content = _card };
            _window.Show();
            Dispatcher.UIThread.RunJobs();
        }

        internal void StartBrowse()
        {
            Button browse = Assert.IsType<Button>(_card.FindControl<Control>("BrowseButton"));
            browse.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        internal Task BrowseAsync()
        {
            Task previous = _inspection.ActiveTask;
            StartBrowse();
            return WaitForInspectionAsync(previous);
        }

        internal async Task DropAsync(string path)
        {
            Task previous = _inspection.ActiveTask;
            await FirmwareDropProcessSmokeTests.RaiseDropAsync(_window, _card, path);
            await WaitForInspectionAsync(previous);
        }

        private Task WaitForInspectionAsync(Task previous)
        {
            Task current = _inspection.ActiveTask;
            Assert.NotSame(previous, current);
            return current.WaitAsync(TimeSpan.FromSeconds(15), TestContext.Current.CancellationToken);
        }

        public async ValueTask DisposeAsync()
        {
            await ReportControlTestHost.CloseAndFlushAsync(_window);
        }
    }
}
