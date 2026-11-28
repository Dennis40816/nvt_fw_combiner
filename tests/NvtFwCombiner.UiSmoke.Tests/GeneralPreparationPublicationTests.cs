// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>General preparation failures replace the complete output publication for the current draft.</summary>
public sealed class GeneralPreparationPublicationTests
{
    private const string FailureCode = "general.preparation.test-failure";

    /// <summary>Both first-attempt and later failures remove geometry and retain the localized inspection reason.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task FailedPreparationPublishesOnlyTheLocalizedUnavailableNotice(bool replace, bool firstAttempt)
    {
        using var workspace = TempWorkspace.Create("general-preparation-publication");
        ControlledGeneralAuthoring? authoring = null;
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel(inner =>
            authoring = new(inner) { FailureCode = firstAttempt ? FailureCode : null });
        GeneralMappingRowViewModel mapping = await LoadDraftAsync(shell, workspace, replace);
        if (!firstAttempt)
        {
            AssertAccepted(Layout(shell, replace).Current);
            authoring!.FailureCode = FailureCode;
            mapping.TargetStartAddress = "0x3E024";
            await SettleAsync(shell, replace);
        }

        AssertUnavailable(shell, replace, FailureCode);
        Assert.Equal($"Inspection did not complete ({FailureCode}). The current selection can be retried safely.",
            Layout(shell, replace).Current.Panel!.Notice!.Reason);
        Assert.False(replace ? shell.Replace.CanBuildReplace : shell.Merge.CanBuildMerge);
        Assert.True(Inspection(shell, replace).Loading.CanRetry);
        using var panel = new OutputLayoutPanelTestHost(Layout(shell, replace).Current.Panel);
        Assert.Contains(panel.Panel.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == Inspection(shell, replace).Loading.Detail);
        Assert.Empty(panel.Bar.Children);

        shell.SelectedLanguage = "Traditional Chinese";

        AssertUnavailable(shell, replace, FailureCode);
        Assert.Equal($"檢查未完成（{FailureCode}）。可安全重試目前選取內容。",
            Layout(shell, replace).Current.Panel!.Notice!.Reason);
        Assert.Equal("重試", Inspection(shell, replace).Loading.RetryLabel);
    }

    /// <summary>Retry replaces a failed publication with the newly accepted revision and addresses.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SuccessfulRetryRestoresTheCompletePanel(bool replace)
    {
        using var workspace = TempWorkspace.Create("general-preparation-retry");
        ControlledGeneralAuthoring? authoring = null;
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel(inner =>
            authoring = new(inner) { FailureCode = FailureCode });
        _ = await LoadDraftAsync(shell, workspace, replace);
        AssertUnavailable(shell, replace, FailureCode);
        authoring!.FailureCode = null;

        await Inspection(shell, replace).TryRetryAsync(TestContext.Current.CancellationToken);

        Assert.Equal(WorkflowInspectionAttemptState.Succeeded, Inspection(shell, replace).State);
        AssertAccepted(Layout(shell, replace).Current);
        Assert.False(Inspection(shell, replace).Loading.CanRetry);
    }

    /// <summary>Leaving the failed draft clears its notice; re-entering General can prepare normally.</summary>
    [AvaloniaTheory]
    [InlineData(false, "clear")]
    [InlineData(true, "clear")]
    [InlineData(false, "mode")]
    [InlineData(true, "mode")]
    [InlineData(false, "ic")]
    [InlineData(true, "ic")]
    [InlineData(false, "catalog")]
    [InlineData(true, "catalog")]
    public async Task ClearingInputsOrChangingContextRemovesTheFailedDraftNotice(bool replace, string change)
    {
        using var workspace = TempWorkspace.Create("general-preparation-context");
        ControlledGeneralAuthoring? authoring = null;
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel(inner =>
            authoring = new(inner) { FailureCode = FailureCode });
        _ = await LoadDraftAsync(shell, workspace, replace);
        AssertUnavailable(shell, replace, FailureCode);
        authoring!.FailureCode = null;

        switch (change)
        {
            case "clear":
                shell.WorkflowSession.ClearSelectedInputs(replace ? ShellPage.Replace : ShellPage.Merge);
                break;
            case "mode":
                if (replace)
                {
                    shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
                }
                else
                {
                    shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge;
                }
                Assert.NotEqual(OutputLayoutNoticeKind.Unavailable, Layout(shell, replace).Current.Panel?.Notice?.Kind);
                if (replace)
                {
                    shell.Replace.SelectedReplaceMode = ExperienceIds.GeneralReplace;
                }
                else
                {
                    shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
                }
                break;
            case "ic":
                shell.WorkflowSession.SelectedIc = "NT51929";
                break;
            case "catalog":
                if (replace)
                {
                    shell.Replace.InvalidateCanonicalCatalogSessions();
                    shell.Replace.RefreshReplaceMemoryMapState(refreshAuthoring: false);
                }
                else
                {
                    shell.Merge.InvalidateCanonicalCatalogSessions();
                    shell.Merge.RefreshMergeMemoryMapState(refreshAuthoring: false);
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(change));
        }
        await SettleAsync(shell, replace);

        Assert.NotEqual(OutputLayoutNoticeKind.Unavailable, Layout(shell, replace).Current.Panel?.Notice?.Kind);
        if (change == "mode")
        {
            if (replace)
            {
                // A mode switch clears the Replace slots, so the draft needs its base again before it can prepare.
                await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
                    workspace.PathFor("base.bin"), TestContext.Current.CancellationToken);
                await SettleAsync(shell, replace);
            }
            AssertAccepted(Layout(shell, replace).Current);
        }
    }

    /// <summary>A cancelled producer that still returns cannot publish its failure or clear a newer draft's failure.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task StalePreparationCannotReplaceTheNewDraftPublication(bool replace, bool staleFails)
    {
        using var workspace = TempWorkspace.Create("general-preparation-stale");
        ControlledGeneralAuthoring? authoring = null;
        MainWindowViewModel shell = PresentationTestHost.CreateViewModel(inner =>
            authoring = new(inner) { FailureCode = FailureCode });
        GeneralMappingRowViewModel mapping = await LoadDraftAsync(shell, workspace, replace);
        AssertUnavailable(shell, replace, FailureCode);
        authoring!.FailureCode = staleFails ? "general.preparation.stale" : null;
        authoring.HoldNextPreparation = true;
        try
        {
            mapping.TargetStartAddress = "0x3E024";
            await authoring.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            Assert.NotEqual(OutputLayoutNoticeKind.Unavailable, Layout(shell, replace).Current.Panel?.Notice?.Kind);
            Task stale = Inspection(shell, replace).ActiveTask;
            authoring.FailureCode = "general.preparation.current";
            mapping.TargetStartAddress = "0x3E028";
            Task current = Inspection(shell, replace).ActiveTask;
            Assert.NotSame(stale, current);
            List<OutputLayoutPublication> publications = [];
            Layout(shell, replace).PropertyChanged += (_, _) => publications.Add(Layout(shell, replace).Current);

            authoring.Release.SetResult();
            await current.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
            await stale.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

            AssertUnavailable(shell, replace, "general.preparation.current");
            Assert.NotEmpty(publications);
            Assert.All(publications, publication =>
            {
                Assert.Null(publication.Revision);
                Assert.DoesNotContain("general.preparation.stale", publication.Panel?.Notice?.Reason ?? "", StringComparison.Ordinal);
            });
            Assert.Equal("0x3E028", mapping.TargetStartAddress);
        }
        finally
        {
            _ = authoring.Release.TrySetResult();
        }
    }

    /// <summary>The real Hex routes discard an earlier file layout without removing either source option.</summary>
    [AvaloniaTheory]
    [InlineData(GeneralMappingSourceKind.HexFill, "FF")]
    [InlineData(GeneralMappingSourceKind.HexOverwrite, "A55A1020")]
    public async Task HexPreparationFailureDiscardsThePreviousReplaceLayout(GeneralMappingSourceKind kind, string value)
    {
        using var workspace = TempWorkspace.Create("general-preparation-hex");
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        AssertAccepted(host.Shell.Replace.OutputLayout.Current);
        GeneralReplaceMappingViewModel mapping = Assert.Single(host.Shell.Replace.GeneralReplaceMappings);

        mapping.SelectedSource = mapping.SourceOptions.Single(option => option.Kind == kind);
        mapping.InlineValue = value;
        await host.SettleAsync();

        AssertUnavailable(host.Shell, replace: true, "replace.workflow.not-supported");
        Assert.Contains(mapping.SourceOptions, static option => option.Kind == GeneralMappingSourceKind.HexFill);
        Assert.Contains(mapping.SourceOptions, static option => option.Kind == GeneralMappingSourceKind.HexOverwrite);
    }

    private static async Task<GeneralMappingRowViewModel> LoadDraftAsync(
        MainWindowViewModel shell, TempWorkspace workspace, bool replace)
    {
        shell.WorkflowSession.SelectedIc = "NT51926";
        GeneralMappingRowViewModel mapping;
        if (replace)
        {
            MainWindowViewModelTestExtensions.OpenReplace(shell, ExperienceIds.GeneralReplace);
            await shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
                workspace.Write("base.bin", FirmwareByteTestData.CreatePattern(0x40000, 0x26)),
                TestContext.Current.CancellationToken);
            mapping = Assert.Single(shell.Replace.GeneralReplaceMappings);
        }
        else
        {
            shell.ShowMergeCommand.Execute(null);
            shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
            shell.Merge.GeneralMergeOutputLength = "0x40000";
            mapping = Assert.Single(shell.Merge.GeneralMergeMappings);
        }
        mapping.TargetStartAddress = "0x3E020";
        mapping.Length = "0x4";
        await shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]), TestContext.Current.CancellationToken);
        await SettleAsync(shell, replace);
        return mapping;
    }

    private static OutputLayoutPresentationViewModel Layout(MainWindowViewModel shell, bool replace)
    {
        return replace ? shell.Replace.OutputLayout : shell.Merge.OutputLayout;
    }

    private static WorkflowInspectionLifecycle Inspection(MainWindowViewModel shell, bool replace)
    {
        return replace ? shell.Replace.Inspection : shell.Merge.Inspection;
    }

    private static Task SettleAsync(MainWindowViewModel shell, bool replace)
    {
        return Inspection(shell, replace).ActiveTask.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    private static void AssertAccepted(OutputLayoutPublication publication)
    {
        _ = Assert.NotNull(publication.Revision);
        Assert.NotEmpty(publication.Rows);
        Assert.NotEmpty(publication.CoverageSegments);
        Assert.NotEmpty(publication.CoverageRows);
        Assert.Null(publication.Panel!.Notice);
        Assert.Equal("0x00000", publication.StartAddress);
        Assert.Equal("0x3FFFF", publication.EndAddress);
    }

    private static void AssertUnavailable(MainWindowViewModel shell, bool replace, string code)
    {
        OutputLayoutPublication publication = Layout(shell, replace).Current;
        Assert.Null(publication.Map);
        Assert.Null(publication.Revision);
        Assert.Empty(publication.RangeLabel);
        Assert.Empty(publication.StartAddress);
        Assert.Empty(publication.EndAddress);
        Assert.Empty(publication.Rows);
        Assert.Empty(publication.CoverageSegments);
        Assert.Empty(publication.CoverageRows);
        OutputLayoutPanelModel panel = Assert.IsType<OutputLayoutPanelModel>(publication.Panel);
        Assert.Empty(panel.Segments);
        Assert.Empty(panel.RowSegments);
        Assert.Empty(panel.CoverageRows);
        Assert.Empty(panel.ContextRows);
        Assert.Empty(panel.Rows);
        Assert.Empty(panel.CapacityLabel);
        Assert.Empty(panel.RangeLabel);
        Assert.Empty(panel.StartAddress);
        Assert.Empty(panel.EndAddress);
        Assert.Empty(panel.LaneLinks);
        Assert.Null(panel.Bank);
        Assert.Equal(OutputLayoutNoticeKind.Unavailable, panel.Notice!.Kind);
        Assert.Equal(Inspection(shell, replace).Loading.Title, panel.Notice.Title);
        Assert.Equal(Inspection(shell, replace).Loading.Detail, panel.Notice.Reason);
        Assert.Contains(code, panel.Notice.Reason, StringComparison.Ordinal);
    }

    private sealed class ControlledGeneralAuthoring(IGeneralAuthoring inner) : IGeneralAuthoring
    {
        internal string? FailureCode { get; set; }
        internal bool HoldNextPreparation { get; set; }
        internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public GeneralAuthoringAdmissionResult GetMergeAdmission(string icId, GeneralMergeDraftState draft)
        {
            return inner.GetMergeAdmission(icId, draft);
        }

        public GeneralAuthoringAdmissionResult? GetReplaceAdmission(string icId, long referenceCapacity, GeneralMappingDraftState mappingDraft)
        {
            return inner.GetReplaceAdmission(icId, referenceCapacity, mappingDraft);
        }

        public string GetDefaultOutputLength(string icId)
        {
            return inner.GetDefaultOutputLength(icId);
        }

        public string GetDefaultOutputFillByte(string icId)
        {
            return inner.GetDefaultOutputFillByte(icId);
        }

        public ValueTask<GeneralAuthoringSessionPreparation> PrepareMergeSessionAsync(AuthoringSessionState session,
            string icId, GeneralMergeDraftState draft, CancellationToken cancellationToken,
            IProgress<AuthoringInspectionProgress>? progress = null)
        {
            return CompleteAsync(() => inner.PrepareMergeSessionAsync(session, icId, draft, cancellationToken, progress));
        }

        public ValueTask<GeneralAuthoringSessionPreparation> PrepareReplaceSessionAsync(AuthoringSessionState session,
            string icId, string number, string referencePath, GeneralMappingDraftState draft, CancellationToken cancellationToken,
            IProgress<AuthoringInspectionProgress>? progress = null)
        {
            return CompleteAsync(() => inner.PrepareReplaceSessionAsync(session, icId, number, referencePath, draft, cancellationToken, progress));
        }

        private async ValueTask<GeneralAuthoringSessionPreparation> CompleteAsync(Func<ValueTask<GeneralAuthoringSessionPreparation>> prepare)
        {
            bool hold = HoldNextPreparation;
            HoldNextPreparation = false;
            GeneralAuthoringSessionPreparation result = FailureCode is { } code
                ? new(null, [new(code, "Controlled preparation failure.")])
                : await prepare();
            if (hold)
            {
                Entered.SetResult();
                // Deliberately ignore cancellation to exercise the presentation's stale-result guard.
                await Release.Task;
            }
            return result;
        }
    }
}
