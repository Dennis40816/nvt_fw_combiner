// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Rejected edits and input inspections must withdraw previously successful output geometry.</summary>
public sealed class StaleOutputLayoutTests
{
    /// <summary>A cleared field cannot keep the previous General Merge regions or writes current.</summary>
    [AvaloniaTheory]
    [InlineData("output-length", true)]
    [InlineData("output-fill", false)]
    [InlineData("source", true)]
    [InlineData("target", false)]
    [InlineData("length", true)]
    public async Task ClearedGeneralMergeFieldWithdrawsOnlyOnCommitAndRecovers(string field, bool enter)
    {
        using var workspace = TempWorkspace.Create("stale-output-layout-merge");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        MainWindowViewModel shell = host.Shell;
        shell.WorkflowSession.SelectedIc = "NT51926";
        shell.ShowMergeCommand.Execute(null);
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        shell.Merge.GeneralMergeOutputLength = "0x40000";
        GeneralMergeMappingViewModel mapping = Assert.Single(shell.Merge.GeneralMergeMappings);
        mapping.TargetStartAddress = "0x3E020";
        mapping.Length = "0x4";
        await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]), TestContext.Current.CancellationToken);
        WorkflowInspectionLifecycle inspection = shell.Merge.Inspection;
        await SettleAsync(host, inspection);
        OutputLayoutPresentationViewModel layout = shell.Merge.OutputLayout;
        OutputLayoutPublication successful = layout.Current;
        AssertSuccessful(successful);

        TextBox box = FindBox(host, field);
        string goodValue = box.Text!;
        Assert.True(box.Focus(NavigationMethod.Tab));
        box.SetCurrentValue(TextBox.TextProperty, string.Empty);
        await SettleAsync(host, inspection);
        Assert.Equal("0x", box.Text);
        Assert.False(shell.Merge.CanBuildMerge);
        AssertSuccessful(layout.Current);

        if (enter)
        {
            host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        }
        else
        {
            Assert.True(host.Window.GetVisualDescendants().OfType<Button>()
                .First(static button => button.IsEffectivelyVisible && button.IsEnabled && button.Focusable).Focus());
        }

        host.Render();
        AssertWithdrawn(successful, layout.Current);

        shell.SelectedLanguage = "Traditional Chinese";
        await SettleAsync(host, inspection);
        AssertWithdrawn(successful, layout.Current);

        shell.Merge.RefreshMergeMemoryMapState();
        AssertWithdrawn(successful, layout.Current);

        shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        await SettleAsync(host, inspection);
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        await SettleAsync(host, inspection);
        AssertNotResurrected(layout.Current);

        FindBox(host, field).SetCurrentValue(TextBox.TextProperty, goodValue);
        await SettleAsync(host, inspection);
        AssertSuccessful(layout.Current);
        Assert.Equal(successful.StartAddress, layout.Current.StartAddress);
        Assert.Equal(successful.EndAddress, layout.Current.EndAddress);
    }

    /// <summary>A cleared General Replace field withdraws the previous write plan once it is committed.</summary>
    [AvaloniaTheory]
    [InlineData("target")]
    [InlineData("length")]
    public async Task ClearedGeneralReplaceFieldWithdrawsOnCommitAndRecovers(string field)
    {
        using var workspace = TempWorkspace.Create("stale-output-layout-replace");
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.WorkflowSession.SelectedIc = "NT51926";
        OpenReplace(shell, ExperienceIds.GeneralReplace);
        await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            workspace.Write("base.bin", FirmwareByteTestData.CreatePattern(0x40000, 0x26)),
            TestContext.Current.CancellationToken);
        GeneralReplaceMappingViewModel mapping = Assert.Single(shell.Replace.GeneralReplaceMappings);
        mapping.TargetStartAddress = "0x3E020";
        mapping.Length = "0x4";
        await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]), TestContext.Current.CancellationToken);
        WorkflowInspectionLifecycle inspection = shell.Replace.Inspection;
        await SettleAsync(inspection);
        OutputLayoutPresentationViewModel layout = shell.Replace.OutputLayout;
        OutputLayoutPublication successful = layout.Current;
        AssertSuccessful(successful);

        if (field == "target") { mapping.TargetStartAddress = "0x"; }
        else { mapping.Length = "0x"; }
        await SettleAsync(inspection);
        Assert.False(shell.Replace.CanBuildReplace);
        AssertSuccessful(layout.Current);

        shell.Replace.CommitGeneralField();
        AssertWithdrawn(successful, layout.Current);

        shell.Replace.RefreshReplaceMemoryMapState();
        AssertWithdrawn(successful, layout.Current);

        mapping.TargetStartAddress = "0x3E020";
        mapping.Length = "0x4";
        await SettleAsync(inspection);
        AssertSuccessful(layout.Current);
    }

    /// <summary>Removing the only file row must not bring the old layout back while the output length stays cleared.</summary>
    [AvaloniaFact]
    public async Task RemovingTheLastFileRowKeepsTheRejectedOutputWithdrawn()
    {
        using var workspace = TempWorkspace.Create("stale-output-layout-remove");
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.WorkflowSession.SelectedIc = "NT51926";
        shell.ShowMergeCommand.Execute(null);
        shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        shell.Merge.GeneralMergeOutputLength = "0x40000";
        GeneralMergeMappingViewModel mapping = Assert.Single(shell.Merge.GeneralMergeMappings);
        mapping.TargetStartAddress = "0x3E020";
        mapping.Length = "0x4";
        await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]), TestContext.Current.CancellationToken);
        await SettleAsync(shell.Merge.Inspection);
        OutputLayoutPublication successful = shell.Merge.OutputLayout.Current;
        AssertSuccessful(successful);

        shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        shell.Merge.GeneralMergeOutputLength = "0x";
        await SettleAsync(shell.Merge.Inspection);
        shell.Merge.CommitGeneralField();
        AssertWithdrawn(successful, shell.Merge.OutputLayout.Current);

        Assert.True(shell.Merge.RemoveGeneralMapping(mapping));
        await SettleAsync(shell.Merge.Inspection);
        AssertWithdrawn(successful, shell.Merge.OutputLayout.Current);
    }

    /// <summary>Saving incompatible Event Buffer recognition values withdraws the accepted AB geometry.</summary>
    [AvaloniaFact]
    public async Task FailedAbFormatReapplyWithdrawsSuccessfulLayout()
    {
        using var workspace = TempWorkspace.Create("stale-output-layout-ab-format");
        MainWindowViewModel shell = await PresentationTestHost.CreateConfiguredFormatViewModelAsync(workspace);
        shell.ShowMergeCommand.Execute(null);
        shell.WorkflowSession.SelectedIc = "NT51950";
        shell.WorkflowSession.SelectedNumber = IcNumberSelectionTokens.SingleChip;
        shell.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        await shell.WorkflowSession.SetAbDummyDpModeAsync(true, TestContext.Current.CancellationToken);
        Assert.True(shell.Merge.UseDummyDpForAbMerge);
        byte[] tp = new byte[0x37000];
        tp[0x22200] = 0x31;
        tp[0x22201] = 0xCE;
        tp[0x2220C] = 0x97;
        tp[0x36000] = 0x42;
        tp[0x36001] = 0xBD;
        tp[0x36017] = 1;
        new byte[] { 0, 0x4E, 0x56, 0x54 }.CopyTo(tp, 0x36FFC);
        string a = workspace.Write("a.bin", tp);
        tp[0x2220C] = 0xA6;
        string b = workspace.Write("b.bin", tp);
        await shell.WorkflowSession.SetSlotFileAsync("tp-a-input", a, TestContext.Current.CancellationToken);
        await shell.WorkflowSession.SetSlotFileAsync("tp-b-input", b, TestContext.Current.CancellationToken);
        await SettleAsync(shell.Merge.Inspection);
        OutputLayoutPublication successful = shell.Merge.OutputLayout.Current;
        AssertSuccessful(successful);

        shell.OpenSettingsCommand.Execute(null);
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await shell.Settings.EventBufferFormatLoadTask;
        EventBufferFormatDraftRowViewModel row = Assert.Single(shell.Settings.EventBufferFormatRows);
        row.RecognitionValues.Clear();
        row.RecognitionValues.Add(0xA6);
        await shell.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        Assert.Equal(shell.Text.EventBufferFormatReapplyFailedLabel, shell.Settings.EventBufferFormatStatus);
        Assert.False(shell.Settings.HasEventBufferFormatUnsavedChanges);
        shell.CloseSettingsCommand.Execute(null);
        await SettleAsync(shell.Merge.Inspection);

        FirmwareSlotViewModel slot = shell.Merge.AbMergeSlots.Single(static slot => slot.SlotId == "tp-a-input");
        Assert.True(slot.BlocksBuild);
        Assert.Null(slot.CurrentInspectionProjection!.AbMergeFacts!.EventBufferFormat);
        Assert.False(shell.Merge.CanBuildMerge);
        AssertWithdrawn(successful, shell.Merge.OutputLayout.Current);

        shell.Merge.RefreshMergeMemoryMapState();
        AssertWithdrawn(successful, shell.Merge.OutputLayout.Current);
        shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
        shell.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        await SettleAsync(shell.Merge.Inspection);
        AssertNotResurrected(shell.Merge.OutputLayout.Current);

        shell.SelectedLanguage = "Traditional Chinese";
        await SettleAsync(shell.Merge.Inspection);
        AssertWithdrawn(successful, shell.Merge.OutputLayout.Current);

        shell.OpenSettingsCommand.Execute(null);
        shell.Settings.SelectSectionCommand.Execute(SettingsSection.EventBufferFormat);
        await shell.Settings.EventBufferFormatLoadTask;
        row = Assert.Single(shell.Settings.EventBufferFormatRows);
        row.RecognitionValues.Add(0x97);
        await shell.Settings.SaveEventBufferFormatCommand.ExecuteAsync(null);
        shell.CloseSettingsCommand.Execute(null);
        await SettleAsync(shell.Merge.Inspection);
        AssertSuccessful(shell.Merge.OutputLayout.Current);
    }

    /// <summary>An exclusively locked replacement must not leave the old CtrlRAM write plan current.</summary>
    [AvaloniaTheory]
    [InlineData("reselect")]
    [InlineData("clear")]
    [InlineData("switch")]
    [InlineData("emptied")]
    public async Task UnreadableCtrlRamReplacementWithdrawsAndRecovers(string then)
    {
        using var workspace = TempWorkspace.Create("stale-output-layout-ctrlram");
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace", "nt51926-fw200-single-auto-prj-597-20260718");
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel();
        shell.WorkflowSession.SelectedIc = "NT51926";
        shell.WorkflowSession.SelectedNumber = IcNumberSelectionTokens.SingleChip;
        OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        string reference = CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "expected-output"));
        string replacement = CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "nf-ctrlram-input"));
        await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase, reference, TestContext.Current.CancellationToken);
        await shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf", replacement, TestContext.Current.CancellationToken);
        await SettleAsync(shell.Replace.Inspection);
        OutputLayoutPublication successful = shell.Replace.OutputLayout.Current;
        AssertSuccessful(successful);

        string unreadable = workspace.Write("locked-ctrlram.bin", File.ReadAllBytes(replacement));
        using var fileLock = new FileStream(unreadable, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        await shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf", unreadable, TestContext.Current.CancellationToken);
        await SettleAsync(shell.Replace.Inspection);

        FirmwareSlotViewModel slot = shell.Replace.ReplaceSlots.Single(static slot => slot.SlotId == "replace-ctrlram-nf");
        Assert.Equal(unreadable, slot.FilePath);
        Assert.Equal(WorkflowInspectionAttemptState.Failed, shell.Replace.Inspection.State);
        Assert.False(slot.IsInputInspectionPending);
        Assert.True(slot.IsInputInspectionBlocking);
        Assert.True(slot.BlocksBuild);
        Assert.False(shell.Replace.CanBuildReplace);
        AssertWithdrawn(successful, shell.Replace.OutputLayout.Current);

        shell.Replace.RefreshReplaceMemoryMapState();
        AssertWithdrawn(successful, shell.Replace.OutputLayout.Current);

        shell.SelectedLanguage = "Traditional Chinese";
        await SettleAsync(shell.Replace.Inspection);
        AssertWithdrawn(successful, shell.Replace.OutputLayout.Current);

        if (then == "switch")
        {
            shell.Replace.SelectedReplaceMode = ExperienceIds.GeneralReplace;
            await SettleAsync(shell.Replace.Inspection);
            shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
            await SettleAsync(shell.Replace.Inspection);
            AssertNotResurrected(shell.Replace.OutputLayout.Current);
            return;
        }

        if (then == "emptied")
        {
            fileLock.Dispose();
            await File.WriteAllBytesAsync(unreadable, [], TestContext.Current.CancellationToken);
            await shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf", unreadable, TestContext.Current.CancellationToken);
            await SettleAsync(shell.Replace.Inspection);
            Assert.Equal(OutputLayoutNoticeKind.Blocked, shell.Replace.OutputLayout.Current.Panel?.Notice?.Kind);
        }

        if (then == "clear")
        {
            await shell.WorkflowSession.ClearSlotFileAsync("replace-ctrlram-nf", TestContext.Current.CancellationToken);
            await SettleAsync(shell.Replace.Inspection);
            Assert.NotEqual(OutputLayoutNoticeKind.Unavailable, shell.Replace.OutputLayout.Current.Panel?.Notice?.Kind);
            Assert.NotEmpty(shell.Replace.OutputLayout.Current.CoverageSegments);
        }
        await shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf", replacement, TestContext.Current.CancellationToken);
        await SettleAsync(shell.Replace.Inspection);
        AssertSuccessful(shell.Replace.OutputLayout.Current);
    }

    /// <summary>Every current inspection failure withdraws geometry; superseded attempts cannot withdraw it.</summary>
    [AvaloniaTheory]
    [InlineData("changed", false)]
    [InlineData("incomplete", false)]
    [InlineData("exception", false)]
    [InlineData("changed", true)]
    [InlineData("incomplete", true)]
    [InlineData("exception", true)]
    [InlineData("cancelled", true)]
    public async Task CtrlRamInspectionFailuresRespectSelectionLifetime(string failure, bool superseded)
    {
        using var workspace = TempWorkspace.Create("stale-output-layout-inspection");
        PresentationHostServices services = PresentationTestHost.CreateServices("test-app");
        var controlled = new ControlledInspection(services.Composition.FirmwareInspection);
        var shell = new MainWindowViewModel("test-shell", "test-app", ShellLanguage.English, services, controlled);
        _ = PresentationTestHost.PublishCanonicalCatalog(services, shell);
        shell.WorkflowSession.SelectedIc = "NT51926";
        shell.WorkflowSession.SelectedNumber = IcNumberSelectionTokens.SingleChip;
        OpenReplace(shell, ExperienceIds.CtrlRamReplace);
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase(
            "ctrlram-replace", "nt51926-fw200-single-auto-prj-597-20260718");
        string reference = CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "expected-output"));
        string replacement = CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "nf-ctrlram-input"));
        await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase, reference, TestContext.Current.CancellationToken);
        await shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf", replacement, TestContext.Current.CancellationToken);
        await SettleAsync(shell.Replace.Inspection);
        OutputLayoutPublication successful = shell.Replace.OutputLayout.Current;
        AssertSuccessful(successful);
        string bad = workspace.Write("rejected.bin", File.ReadAllBytes(replacement));
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var notices = new List<OutputLayoutNoticeKind?>();
        shell.Replace.OutputLayout.PropertyChanged += (_, _) => notices.Add(shell.Replace.OutputLayout.Current.Panel?.Notice?.Kind);
        controlled.Intercept = async (inputs, result) =>
        {
            if (!inputs.Any(input => input.Path == bad)) { return result; }
            entered.SetResult();
            if (superseded) { await release.Task; }
            return failure switch
            {
                "changed" => new(result.InspectionsById, result.FileStamps, [bad]),
                "incomplete" => new(new Dictionary<string, FirmwareInspectionSnapshot>(), result.FileStamps, []),
                "cancelled" => throw new OperationCanceledException(),
                _ => throw new IOException("Injected inspection failure."),
            };
        };

        Task rejected = shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf", bad, TestContext.Current.CancellationToken);
        if (superseded)
        {
            try
            {
                await entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                Task successor = shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf", replacement,
                    TestContext.Current.CancellationToken);
                release.SetResult();
                await Task.WhenAll(rejected, successor);
                Assert.DoesNotContain(OutputLayoutNoticeKind.Unavailable, notices);
            }
            finally
            {
                _ = release.TrySetResult();
            }
        }
        else
        {
            await rejected;
            await SettleAsync(shell.Replace.Inspection);
            AssertWithdrawn(successful, shell.Replace.OutputLayout.Current);
            shell.SelectedLanguage = "Traditional Chinese";
            shell.Replace.RefreshReplaceMemoryMapState();
            AssertWithdrawn(successful, shell.Replace.OutputLayout.Current);
            await shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf", replacement, TestContext.Current.CancellationToken);
        }
        await SettleAsync(shell.Replace.Inspection);
        AssertSuccessful(shell.Replace.OutputLayout.Current);
    }

    private sealed class ControlledInspection(
        IFirmwareInspection inner) : IFirmwareInspection
    {
        internal Func<IReadOnlyList<FirmwareInspectionSnapshotInput>, FirmwareInspectionBatchResult,
            Task<FirmwareInspectionBatchResult>>? Intercept
        {
            get;
            set;
        }

        public async ValueTask<FirmwareInspectionBatchResult> InspectFirmwareBatchAsync(
            string icId, IReadOnlyList<FirmwareInspectionSnapshotInput> inputs, CancellationToken cancellationToken,
            IProgress<AuthoringInspectionProgress>? progress = null)
        {
            FirmwareInspectionBatchResult result = await inner.InspectFirmwareBatchAsync(icId, inputs, cancellationToken, progress);
            return Intercept is { } intercept ? await intercept(inputs, result) : result;
        }

        public CtrlRamInspectionDisplay ProjectCtrlRamInspectionDisplay(
            string icId, string numberToken, FirmwareConfigMetadataSnapshot? baseFirmware)
        {
            return inner.ProjectCtrlRamInspectionDisplay(icId, numberToken, baseFirmware);
        }
    }

    private static async Task SettleAsync(MergeOutputLayoutTestHost host, WorkflowInspectionLifecycle inspection)
    {
        for (int pass = 0; pass < 3; pass++)
        {
            await SettleAsync(inspection);
            host.Render();
        }
    }

    private static TextBox FindBox(MergeOutputLayoutTestHost host, string field)
    {
        host.Render();
        ShellTextResources text = host.Shell.Text;
        string name = field switch
        {
            "output-length" => text.OutputLengthLabel,
            "output-fill" => text.OutputFillByteLabel,
            "source" => text.SourceStartLabel,
            "target" => text.TargetStartLabel,
            _ => text.LengthLabel,
        };
        return Assert.Single(host.Window.GetVisualDescendants().OfType<TextBox>(),
            box => box.IsEffectivelyVisible && AutomationProperties.GetName(box) == name);
    }

    private static void AssertNotResurrected(OutputLayoutPublication current)
    {
        string observed = Describe(current);
        TestContext.Current.TestOutputHelper!.WriteLine("After switching back: " + observed);
        bool shownAsCurrent = current.Panel is { Notice: null } panel &&
            panel.RowSegments.Any(static segment => segment.IsSelectedForWrite);
        Assert.False(shownAsCurrent, "A rejected input state shows a write plan again. " + observed);
    }

    private static Task SettleAsync(WorkflowInspectionLifecycle inspection)
    {
        return inspection.ActiveTask.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    private static void AssertSuccessful(OutputLayoutPublication publication)
    {
        TestContext.Current.TestOutputHelper!.WriteLine("Successful: " + Describe(publication));
        _ = Assert.NotNull(publication.Revision);
        Assert.NotEmpty(publication.Rows);
        Assert.NotEmpty(publication.CoverageSegments);
        Assert.NotEmpty(publication.CoverageRows);
        Assert.NotEmpty(publication.StartAddress);
        Assert.NotEmpty(publication.EndAddress);
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(publication.Panel);
        Assert.Null(panel.Notice);
        Assert.NotEmpty(panel.Segments);
        Assert.NotEmpty(panel.Rows);
        Assert.Contains(panel.RowSegments, static segment => segment.IsSelectedForWrite);
    }

    private static void AssertWithdrawn(OutputLayoutPublication successful, OutputLayoutPublication current)
    {
        Assert.Equal(OutputLayoutNoticeKind.Unavailable, current.Panel?.Notice?.Kind);
        string observed = Describe(current);
        TestContext.Current.TestOutputHelper!.WriteLine("After failure: " + observed);
        bool retainsRows = current.Rows.Any(row => successful.Rows.Any(previous => previous.RangeLabel == row.RangeLabel));
        bool cleared = current.Map is null && current.CoverageSegments.Count == 0 && current.CoverageRows.Count == 0 &&
            current.StartAddress.Length == 0 && current.EndAddress.Length == 0 && !retainsRows &&
            (current.Panel is null || (current.Panel.Segments.Count == 0 && current.Panel.RowSegments.Count == 0 &&
                current.Panel.CoverageRows.Count == 0 && current.Panel.ContextRows.Count == 0 && current.Panel.Rows.Count == 0 &&
                current.Panel.StartAddress.Length == 0 && current.Panel.EndAddress.Length == 0));
        Assert.True(cleared, "Expected previous successful regions, ranges and write segments to be withdrawn. " + observed);
    }

    private static string Describe(OutputLayoutPublication publication)
    {
        OutputLayoutPanelModel? panel = publication.Panel;
        MemoryCoverageSegmentViewModel? example = panel?.RowSegments.FirstOrDefault(static segment => segment.IsSelectedForWrite)
            ?? (publication.CoverageSegments.Count > 0 ? publication.CoverageSegments[0] : null);
        return FormattableString.Invariant($"rows={publication.Rows.Count}; coverageSegments={publication.CoverageSegments.Count}; coverageRows={publication.CoverageRows.Count}; ") +
            FormattableString.Invariant($"mapRegions={publication.Map?.Regions.Count ?? 0}; mapBlocks={publication.Map?.Blocks.Count ?? 0}; ") +
            FormattableString.Invariant($"panelSegments={panel?.Segments.Count ?? 0}; panelRowSegments={panel?.RowSegments.Count ?? 0}; panelRows={panel?.Rows.Count ?? 0}; ") +
            FormattableString.Invariant($"panelWriteSegments={panel?.RowSegments.Count(static segment => segment.IsSelectedForWrite) ?? 0}; panelErrors={panel?.ErrorCount ?? 0}; ") +
            FormattableString.Invariant($"extent={publication.StartAddress}..{publication.EndAddress}; example={example?.AddressSpaceId} [0x{example?.RangeStart:X}, 0x{example?.RangeEndExclusive:X}); notice={panel?.Notice?.Kind.ToString() ?? "none"}");
    }
}
