// Copyright (c) 2026. All rights reserved.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>Exercises rejected General edits without replacing their visible diagnosis.</summary>
public sealed partial class GeneralWorkflowTests
{
    /// <summary>A checked range can block Build without offering to retry the same check.</summary>
    [AvaloniaFact]
    public async Task RefusedTargetRangeFinishesInspectionWithoutRetry()
    {
        using var workspace = TempWorkspace.Create("refused-target");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        MergePresentationViewModel merge = host.Shell.Merge;
        Assert.Single(merge.GeneralMergeMappings).TargetStartAddress = "0x3FFFF";
        await host.SettleAsync();

        Assert.Equal(GeneralAuthoringIssueCodes.TargetOutOfBounds, Assert.Single(merge.GeneralMergeAdmission!.Issues).Code);
        Assert.Equal(OutputLayoutNoticeKind.Blocked, host.Model.Notice!.Kind);
        Assert.False(merge.CanBuildMerge);
        Assert.True(merge.CanSaveRuleAs);
        Assert.Equal(WorkflowInspectionAttemptState.Succeeded, merge.Inspection.State);
        Assert.False(merge.Inspection.Loading.IsVisible);
        Assert.False(merge.Inspection.Loading.CanRetry);
    }

    /// <summary>The tree includes a source added after two earlier sources conflict.</summary>
    [AvaloniaFact]
    public async Task OverlapKeepsTheUninvolvedSourceInTheLayoutTree()
    {
        using var workspace = TempWorkspace.Create("overlap-third-source");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        MergePresentationViewModel merge = host.Shell.Merge;
        merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        merge.GeneralMergeOutputLength = "0x80000";
        await SelectSourceAsync("display.bin", "0x0", "0x10000");
        merge.AddGeneralMergeMapping();
        await SelectSourceAsync("second.bin", "0x8000", "0x10000");
        merge.AddGeneralMergeMapping();
        await SelectSourceAsync("third.bin", "0x40000", "0x8000");
        await host.SettleAsync();

        Assert.Equal(GeneralAuthoringIssueCodes.TargetIntersection, Assert.Single(merge.GeneralMergeAdmission!.Issues).Code);
        OutputLayoutRowList tree = host.Panel.FindControl<OutputLayoutRowList>("LayoutTree")!;
        OutputLayoutNodeViewModel[] sources = [.. tree.GetVisualDescendants().OfType<Button>()
            .Where(button => button.IsEffectivelyVisible && button.Classes.Contains("layoutNodeRow"))
            .Select(button => Assert.IsType<OutputLayoutNodeViewModel>(button.DataContext))];
        Assert.Equal(merge.GeneralMergeMappings.Select(row => row.MappingId), sources.Select(source => source.Node.SourceSlotId));
        Assert.Equal([true, true, false], sources.Select(source => source.HasProblem));
        Assert.Equal([new ByteRange(0x40000, 0x8000)], sources[2].Node.Ranges);
        Assert.False(merge.CanBuildMerge);
        Assert.False(merge.Inspection.Loading.CanRetry);

        async Task SelectSourceAsync(string name, string start, string length)
        {
            GeneralMergeMappingViewModel row = merge.GeneralMergeMappings[^1];
            row.TargetStartAddress = start;
            row.Length = length;
            await host.Shell.WorkflowSession.SetSlotFileAsync(row.MappingId,
                workspace.Write(name, new byte[0x10000]), TestContext.Current.CancellationToken);
        }
    }

    /// <summary>An incomplete address leaves the selected file name visible in Output Layout.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeRejectedEditKeepsSourceFileName()
    {
        using var workspace = TempWorkspace.Create("general-rejected-name");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);

        Assert.Single(host.Shell.Merge.GeneralMergeMappings).TargetStartAddress = "0x";
        await host.SettleAsync();

        Assert.False(host.Shell.Merge.CanBuildMerge);
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.IsEffectivelyVisible && text.Text == "Source 1 · source.bin");
    }

    /// <summary>A removal while an edit is rejected withdraws the ranges of the removed file.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeRemovalAfterRejectedEditWithdrawsRetainedRanges()
    {
        using var workspace = TempWorkspace.Create("general-rejected-removal");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel second = host.Shell.Merge.GeneralMergeMappings[1];
        second.TargetStartAddress = "0x8000";
        second.Length = "0x4";
        await host.Shell.WorkflowSession.SetSlotFileAsync(second.MappingId,
            workspace.Write("other.bin", [0x20, 0x21, 0x22, 0x23]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);

        second.Length = "0x";
        await host.SettleAsync();
        Assert.True(host.Shell.Merge.RemoveGeneralMapping(host.Shell.Merge.GeneralMergeMappings[0]));
        await host.SettleAsync();

        Assert.Same(second, Assert.Single(host.Shell.Merge.GeneralMergeMappings));
        Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.IsEffectivelyVisible && text.Text == "Source 1 · source.bin");
        Assert.Empty(host.Model.Nodes);
        Assert.Equal(OutputLayoutNoticeKind.Waiting, host.Model.Notice?.Kind);
        second.Length = "0x4";
        await host.SettleAsync();
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.IsEffectivelyVisible && text.Text == "Source 1 · other.bin");
    }

    /// <summary>Another file chosen on a card while an edit is rejected withdraws the replaced file's range.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeFileChangeAfterRejectedEditWithdrawsRetainedRanges()
    {
        using var workspace = TempWorkspace.Create("general-rejected-replace");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel mapping = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        mapping.TargetStartAddress = "0x";
        await host.SettleAsync();

        await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId,
            workspace.Write("other.bin", [0x20, 0x21, 0x22, 0x23]), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.IsEffectivelyVisible && text.Text == "Source 1 · source.bin");
        Assert.Empty(host.Model.Nodes);
        Assert.Equal(OutputLayoutNoticeKind.Waiting, host.Model.Notice?.Kind);
        mapping.TargetStartAddress = "0x7000";
        await host.SettleAsync();
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.IsEffectivelyVisible && text.Text == "Source 1 · other.bin");
    }

    /// <summary>Removing an empty card while an edit is rejected never gives two ranges one source number.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeEmptyCardRemovalAfterRejectedEditWithdrawsRetainedRanges()
    {
        using var workspace = TempWorkspace.Create("general-rejected-empty-card");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        host.Shell.Merge.GeneralMergeOutputLength = "0x40000";
        host.Shell.Merge.GeneralMergeOutputFillByte = "0xFF";
        GeneralMergeMappingViewModel empty = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel first = host.Shell.Merge.GeneralMergeMappings[1];
        first.TargetStartAddress = "0x7000";
        first.Length = "0x4";
        await host.Shell.WorkflowSession.SetSlotFileAsync(first.MappingId,
            workspace.Write("source.bin", [0x10, 0x11, 0x12, 0x13]), TestContext.Current.CancellationToken);
        GeneralMergeMappingViewModel second = host.Shell.Merge.GeneralMergeMappings[2];
        second.TargetStartAddress = "0x8000";
        second.Length = "0x4";
        await host.Shell.WorkflowSession.SetSlotFileAsync(second.MappingId,
            workspace.Write("other.bin", [0x20, 0x21, 0x22, 0x23]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
        Assert.Contains(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.IsEffectivelyVisible && text.Text == "Source 3 · other.bin");

        second.Length = "0x";
        await host.SettleAsync();
        Assert.True(host.Shell.Merge.RemoveGeneralMapping(empty));
        await host.SettleAsync();

        Assert.DoesNotContain(host.Panel.GetVisualDescendants().OfType<TextBlock>(),
            static text => text.IsEffectivelyVisible && text.Text == "Source 2 · source.bin");
        Assert.Empty(host.Model.Nodes);
        Assert.Equal(OutputLayoutNoticeKind.Waiting, host.Model.Notice?.Kind);
        second.Length = "0x4";
        await host.SettleAsync();
        string[] shown = [.. host.Panel.GetVisualDescendants().OfType<TextBlock>()
            .Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text ?? string.Empty)];
        Assert.Contains("Source 1 · source.bin", shown);
        Assert.Contains("Source 2 · other.bin", shown);
    }

    /// <summary>An overlapping range is named after the file that is on it now, not the accepted one.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeOverlapNamesTheFileOnEachConflictingRange()
    {
        using var workspace = TempWorkspace.Create("general-overlap-name");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
        GeneralMergeMappingViewModel second = host.Shell.Merge.GeneralMergeMappings[1];
        second.TargetStartAddress = "0x8000";
        second.Length = "0x4";
        await host.Shell.WorkflowSession.SetSlotFileAsync(second.MappingId,
            workspace.Write("other.bin", [0x20, 0x21, 0x22, 0x23]), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);

        second.TargetStartAddress = "0x7000";
        await host.SettleAsync();
        await host.Shell.WorkflowSession.SetSlotFileAsync(second.MappingId,
            workspace.Write("third.bin", [0x30, 0x31, 0x32, 0x33]), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.False(host.Shell.Merge.CanBuildMerge);
        string[] shown = [.. host.Panel.GetVisualDescendants().OfType<TextBlock>()
            .Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text ?? string.Empty)];
        Assert.Contains("Source 1 · source.bin", shown);
        Assert.Contains("Source 2 · third.bin", shown);
        Assert.DoesNotContain("Source 2 · other.bin", shown);
    }

    /// <summary>After an overlap every range comes from the draft, so a third source is named after its current file.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeOverlapNamesAnUninvolvedSourceAfterItsCurrentFile()
    {
        using var workspace = TempWorkspace.Create("general-overlap-third-name");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel second = await AddSourceAsync("0x8000", "other.bin");
        GeneralMergeMappingViewModel third = await AddSourceAsync("0x9000", "kept.bin");
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);

        second.TargetStartAddress = "0x7000";
        await host.SettleAsync();
        await host.Shell.WorkflowSession.SetSlotFileAsync(third.MappingId,
            workspace.Write("new.bin", [0x30, 0x31, 0x32, 0x33]), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        Assert.False(host.Shell.Merge.CanBuildMerge);
        string[] shown = [.. host.Panel.GetVisualDescendants().OfType<TextBlock>()
            .Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text ?? string.Empty)];
        Assert.Contains("Source 3 · new.bin", shown);
        Assert.DoesNotContain("Source 3 · kept.bin", shown);

        async Task<GeneralMergeMappingViewModel> AddSourceAsync(string start, string name)
        {
            host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
            GeneralMergeMappingViewModel row = host.Shell.Merge.GeneralMergeMappings[^1];
            row.TargetStartAddress = start;
            row.Length = "0x4";
            await host.Shell.WorkflowSession.SetSlotFileAsync(row.MappingId,
                workspace.Write(name, [0x20, 0x21, 0x22, 0x23]), TestContext.Current.CancellationToken);
            await host.SettleAsync();
            return row;
        }
    }

    /// <summary>Removing a source outside the overlap keeps both overlapping sources on the map.</summary>
    [AvaloniaFact]
    public async Task GeneralMergeOverlapStaysAfterAnUninvolvedSourceIsRemoved()
    {
        using var workspace = TempWorkspace.Create("general-overlap-third-removed");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        GeneralMergeMappingViewModel second = await AddSourceAsync("0x8000", "other.bin");
        GeneralMergeMappingViewModel third = await AddSourceAsync("0x9000", "kept.bin");
        Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);

        second.TargetStartAddress = "0x7000";
        await host.SettleAsync();
        host.Shell.WorkflowSession.RemoveGeneralMappingRow(third);
        await host.SettleAsync();

        Assert.False(host.Shell.Merge.CanBuildMerge);
        string[] shown = [.. host.Panel.GetVisualDescendants().OfType<TextBlock>()
            .Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text ?? string.Empty)];
        Assert.Contains("Source 1 · source.bin", shown);
        Assert.Contains("Source 2 · other.bin", shown);
        Assert.DoesNotContain("Source 3 · kept.bin", shown);
        // Only the two overlapping sources keep a row: the removed one left none, and the overlap stays marked.
        Assert.Equal(["Source 1 · source.bin", "Source 2 · other.bin"],
            host.Model.Nodes.Where(static node => node.Length == 4).Select(static node => node.DisplayName));
        Assert.Contains(host.Model.Nodes, static node => node.HasProblem);

        async Task<GeneralMergeMappingViewModel> AddSourceAsync(string start, string name)
        {
            host.Shell.Merge.AddGeneralMergeMappingCommand.Execute(null);
            GeneralMergeMappingViewModel row = host.Shell.Merge.GeneralMergeMappings[^1];
            row.TargetStartAddress = start;
            row.Length = "0x4";
            await host.Shell.WorkflowSession.SetSlotFileAsync(row.MappingId,
                workspace.Write(name, [0x20, 0x21, 0x22, 0x23]), TestContext.Current.CancellationToken);
            await host.SettleAsync();
            return row;
        }
    }

    /// <summary>Syntax and admission rejection preserve the trunk notice, coverage and empty issue list.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task GeneralMergeRejectedEditKeepsVisibleDiagnosis(bool rejectedAdmission, bool preparedBefore)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-rejected-visibility");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.GeneralMerge;
        host.Shell.Merge.GeneralMergeOutputLength = "0x10";
        GeneralMergeMappingViewModel mapping = Assert.Single(host.Shell.Merge.GeneralMergeMappings);
        mapping.Length = "2";
        string source = workspace.Write("source.bin", [1, 2]);
        if (preparedBefore)
        {
            await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId, source,
                TestContext.Current.CancellationToken);
            await host.SettleAsync();
            Assert.True(host.Shell.Merge.CanBuildMerge, host.Shell.Merge.MergeReadinessStatus);
        }
        OutputLayoutPublication coverage = host.Shell.Merge.OutputLayout.Current;

        mapping.TargetStartAddress = rejectedAdmission ? "0x10" : "0x";
        if (!preparedBefore)
        {
            await host.Shell.WorkflowSession.SetSlotFileAsync(mapping.MappingId, source,
                TestContext.Current.CancellationToken);
        }
        await host.SettleAsync();

        OutputLayoutTreeTestHost.AssertSameCoverage(coverage, host.Shell.Merge.OutputLayout.Current);
        Assert.False(host.Shell.Merge.CanBuildMerge);
        Assert.False(host.Shell.Merge.BuildMergeCommand.CanExecute(null));
        Assert.False(host.Shell.Merge.PreviewMergeCommand.CanExecute(null));
        Assert.Empty(host.Shell.Merge.Issues.Projection.Model?.Issues ?? []);
        Assert.Equal(preparedBefore, host.Shell.Merge.CurrentIssueSession is not null);
        if (preparedBefore)
        {
            Assert.Empty(host.Shell.Merge.BuildAvailability.Blockers);
        }
        if (rejectedAdmission)
        {
            GeneralAuthoringAdmissionIssue issue = Assert.Single(host.Shell.Merge.GeneralMergeAdmission!.Issues);
            Assert.Equal(GeneralAuthoringIssueCodes.TargetOutOfBounds, issue.Code);
            Assert.Equal(OutputLayoutNoticeKind.Blocked, host.Model.Notice!.Kind);
            Assert.Equal(
                string.Join(Environment.NewLine, host.Shell.Text.Get("MappingTargetOutOfBounds"),
                    $"Source 1 · source.bin · {host.Shell.Text.Get("OutputLabel")} [0x10, 0x12)", host.Shell.Text.Get("MappingTargetOutOfBoundsAction")),
                host.Model.Notice.Reason);
            Assert.Equal(host.Shell.Text.Format("GeneralMergeBlocked", 1), host.Shell.Merge.MergeReadinessStatus);
        }
        else if (preparedBefore)
        {
            Assert.Equal(host.Shell.Text.Format("RuleRangesIncomplete", "Source 1"), host.Shell.Merge.RuleSaveHint);
            Assert.Null(host.Model.Notice);
        }
        else
        {
            Assert.Equal(OutputLayoutNoticeKind.Waiting, host.Model.Notice!.Kind);
            Assert.Equal("Waiting for source mapping", coverage.Panel!.Context.Notice!.Title);
            Assert.False(string.IsNullOrWhiteSpace(host.Model.Notice.Reason));
        }
        if (!rejectedAdmission)
        {
            Assert.True(mapping.HasFile);
            Assert.True(host.Shell.HasMergeBuildBlocker);
            Assert.Equal(["The mapping is incomplete.", "Source 1 · source.bin", "Enter the start addresses and length."],
                host.Shell.MergeBuildBlockerCard.VisibleText.ReplaceLineEndings("\n").Split('\n'));
            host.Shell.SelectedLanguage = "Traditional Chinese";
            Assert.Equal(["映射尚未完成。", "來源 1 · source.bin", "請填妥起始位址與長度。"],
                host.Shell.MergeBuildBlockerCard.VisibleText.ReplaceLineEndings("\n").Split('\n'));
        }
    }

    /// <summary>Both blockers keep the first message visible and disclose each remaining mapping failure.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RejectedMappingsKeepAdditionalReasonsInBothTooltips(bool chinese)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-multiple-errors");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        await host.LoadGeneralAsync(workspace);
        MergePresentationViewModel merge = host.Shell.Merge;
        merge.AddGeneralMergeMapping();
        GeneralMergeMappingViewModel second = merge.GeneralMergeMappings[1];
        second.TargetStartAddress = "0x40000";
        second.Length = "0x4";
        await host.Shell.WorkflowSession.SetSlotFileAsync(second.MappingId,
            workspace.Write("second.bin", [1, 2]), TestContext.Current.CancellationToken);
        merge.GeneralMergeMappings[0].SourceStartAddress = "0x2";
        await host.SettleAsync();

        Assert.False(merge.CanBuildMerge);
        Assert.Equal([GeneralAuthoringIssueCodes.SourceOutOfBounds, GeneralAuthoringIssueCodes.SourceOutOfBounds,
            GeneralAuthoringIssueCodes.TargetOutOfBounds], merge.GeneralMergeAdmission!.Issues.Select(issue => issue.Code));
        ShellTextResources text = host.Shell.Text;
        IssueCardViewModel card = host.Shell.MergeBuildBlockerCard;
        string first = text.Format("SourceCardNumber", 1) + " · source.bin";
        string secondFile = text.Format("SourceCardNumber", 2) + " · second.bin";
        Assert.Equal(string.Join(Environment.NewLine, text.Get("MappingSourceOutOfBounds"),
            text.Format("MergeIssueFileFacts", first, text.FormatInvariant("MappingSourceFacts", "[0x2, 0x6)", 4)),
            text.Get("MappingSourceOutOfBoundsAction")), card.VisibleText);
        Assert.Equal(card.VisibleText, host.Model.Notice!.Reason);
        TextBlock reason = Assert.Single(host.Panel.FindControl<StackPanel>("LayoutNotice")!.GetVisualDescendants()
            .OfType<TextBlock>(), block => block.IsEffectivelyVisible && block.Text == card.VisibleText);
        string detail = Assert.IsType<string>(ToolTip.GetTip(reason));
        Assert.Equal(card.DiagnosticCode + Environment.NewLine + detail, card.DiagnosticTooltip);
        Assert.Collection(detail.Split(Environment.NewLine),
            source => Assert.Contains(text.Get("MappingSourceOutOfBounds") + " " + secondFile, source, StringComparison.Ordinal),
            target => Assert.Contains(text.Get("MappingTargetOutOfBounds") + " " + secondFile, target, StringComparison.Ordinal));

        // An in-bounds overlap keeps the map and replaces the notice with a problem button.
        second.TargetStartAddress = "0x7000";
        await host.SettleAsync();
        Button problem = Assert.Single(host.Panel.FindControl<StackPanel>("LayoutProblems")!.Children.OfType<Button>());
        string tooltip = Assert.IsType<string>(ToolTip.GetTip(problem));
        Assert.Contains(first, tooltip, StringComparison.Ordinal);
        Assert.Contains(text.Get("MappingSourceOutOfBounds") + " " + secondFile, tooltip, StringComparison.Ordinal);
        Assert.Contains(text.Get("MappingTargetIntersectionAction"), tooltip, StringComparison.Ordinal);
    }

    /// <summary>A genuinely incomplete hex edit or rejected admission cannot deliver an earlier preparation.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GeneralMergeRejectedEditRefusesEarlierDelivery(bool rejectedAdmission)
    {
        using TempWorkspace workspace = TempWorkspace.Create("general-rejected-delivery");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadGeneralAsync(workspace);
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        Assert.True(host.Shell.OutputDelivery.IsOpen);

        Assert.Single(host.Shell.Merge.GeneralMergeMappings).TargetStartAddress = rejectedAdmission ? "0x50000" : "0x";
        await host.SettleAsync();
        string output = workspace.PathFor("stale.bin");
        await host.Shell.OutputDelivery.ConfirmLooseAsync(new RunDestination.Loose(OutputTarget.FromPath(output)));

        Assert.False(File.Exists(output));
        Assert.True(host.Shell.OutputDelivery.IsOpen);
        Assert.False(host.Shell.OutputDelivery.CanConfirm);
        Assert.Equal(host.Shell.Text.OutputDeliveryStaleAcceptedSession, host.Shell.OutputDelivery.ValidationMessage);
        host.Shell.OutputDelivery.CancelCommand.Execute(null);
    }
}
