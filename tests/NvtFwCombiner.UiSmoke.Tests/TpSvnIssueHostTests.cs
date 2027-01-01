// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

/// <summary>ADR 0015: the TP SVN warning of an accepted input reaches the production Issues list.</summary>
public sealed class TpSvnIssueHostTests
{
    /// <summary>A synthetic TP with an unwritten stamp is listed as one warning that keeps Build enabled.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnstampedTpInputIsListedAsOneWarning(bool dark)
    {
        using var workspace = TempWorkspace.Create("tpsvn-issue");
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace, 1280, 1200, dark);
        WorkflowSessionPresentationViewModel session = host.Shell.WorkflowSession;
        // Synthetic inputs: a TP with only a readable FWConfig Backup, so its TP SVN stamp stays 00 00 00 00.
        byte[] tp = new byte[0x40000];
        tp[0x2E000] = 0x42;
        tp[0x2E001] = 0xBD;
        tp[0x2E017] = 1;
        new byte[] { 0, 0x4E, 0x56, 0x54 }.CopyTo(tp, 0x2EFFC);
        await session.SetSlotFileAsync(CompositionSlotIds.MergeDp,
            workspace.Write("synthetic-dp.bin", new byte[0x40000]), TestContext.Current.CancellationToken);
        await session.SetSlotFileAsync(CompositionSlotIds.MergeTp,
            workspace.Write("synthetic-tp.bin", tp), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        host.Capture($"tpsvn-issue-{(dark ? "dark" : "light")}");

        // The card already shows the anomaly, so this input is one that ADR 0015 covers.
        FirmwareSlotFactViewModel fact = Assert.Single(host.Shell.Merge.MergeTpSlot.PrimaryFirmwareFacts,
            static item => item.Label == "TP SVN");
        Assert.Equal("00 00 00 00", fact.Value);
        Assert.Equal(FirmwareSlotFactNoteKind.Warning, fact.Note!.Kind);

        MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
        string headline = host.Shell.Merge.Text.Get("MergeIssueTpSvnNotStamped");
        Assert.NotNull(projection.Model);
        IssueListItem row = Assert.Single(projection.Model.Issues, item => item.Message?.Headline == headline);
        Assert.Contains("synthetic-tp.bin", row.Message!.LocationText, StringComparison.Ordinal);
        IssueList list = Assert.Single(host.Window.GetVisualDescendants().OfType<IssueList>());
        Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(),
            text => text.IsEffectivelyVisible && text.Text == headline);
        Assert.Equal(0L, projection.Model.ErrorCount);
        Assert.True(host.Window.BuildPart<Button>("Merge", "BuildButton").IsEnabled);

        // The Standard Merge Build confirmation lists the same warning.
        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Render();
        OutputDeliveryConfirmationViewModel confirmation = host.Shell.OutputDelivery;
        Assert.True(confirmation.IsOpen);
        _ = Assert.Single(confirmation.WarningRows, item => item.Role == headline);
        Assert.Equal(projection.Model.WarningCount, confirmation.WarningCount);
        confirmation.CancelCommand.Execute(null);
    }

    /// <summary>Two unstamped TP sources add two warnings to the AB Merge Build confirmation.</summary>
    [AvaloniaFact]
    public async Task AbMergeConfirmationCountsEachUnstampedTpSource()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        host.Shell.Merge.SelectedMergeMode = ExperienceIds.AbMerge;
        host.Shell.WorkflowSession.SelectedNumber = "single";
        byte[] dp = new byte[0x80000];
        WriteUiAbCmi(dp, 0, major: 0x06, minor: 0x05, jira: 0x123);
        WriteUiAbCmi(dp, 0x40000, major: 0x07, minor: 0x08, jira: 0x456);
        byte[] tp = CreateUiAbTpImage(0x81, 0, 1, 4, 1, 0x5102);
        await host.Shell.WorkflowSession.SetSlotFileAsync("dp-ab-input",
            workspace.Write("synthetic-dp.bin", dp), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("tp-a-input",
            workspace.Write("synthetic-tpa.bin", tp), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("tp-b-input",
            workspace.Write("synthetic-tpb.bin", tp), TestContext.Current.CancellationToken);
        await host.SettleAsync();

        await host.Shell.Merge.RequestBuildOutputDeliveryAsync();
        host.Render();

        OutputDeliveryConfirmationViewModel confirmation = host.Shell.OutputDelivery;
        Assert.True(confirmation.IsOpen);
        string headline = host.Shell.Merge.Text.Get("MergeIssueTpSvnNotStamped");
        OutputConfirmationWarningRow[] rows = [.. confirmation.WarningRows.Where(row => row.Role == headline)];
        Assert.Equal(2, rows.Length);
        Assert.Contains(rows, static row => row.Detail.Contains("synthetic-tpa.bin", StringComparison.Ordinal));
        Assert.Contains(rows, static row => row.Detail.Contains("synthetic-tpb.bin", StringComparison.Ordinal));
        Assert.Equal(confirmation.WarningRows.Count, confirmation.WarningCount);
        Assert.Equal(host.Shell.Merge.Issues.Projection.Model!.WarningCount, confirmation.WarningCount);
        confirmation.CancelCommand.Execute(null);
    }

    /// <summary>A version edit at Build keeps the Base warning in Issues, and the CtrlRAM dialog does not list it.</summary>
    [AvaloniaFact]
    public async Task CtrlRamVersionEditKeepsTheBaseWarningAfterCancel()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, 1280, 1200);
        host.Shell.WorkflowSession.SelectedIc = "NT51926";
        host.Shell.WorkflowSession.SelectedNumber = "single";
        // Synthetic Base with an unwritten stamp; NT51926 declares its Backup at 0x3B000.
        byte[] baseImage = CreateUiAbTpImage(0x42, 0, 2, 0, 0, 0x1234);
        baseImage.AsSpan(UiTpBackupStart, 0x1000).CopyTo(baseImage.AsSpan(0x3B000));
        baseImage.AsSpan(UiTpBackupStart, 0x1000).Clear();
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            workspace.Write("synthetic-base.bin", baseImage), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-nf",
            workspace.Write("nf.bin", CreateHexPattern(0x2A10)), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        ReplacePresentationViewModel replace = host.Shell.Replace;
        string headline = replace.Text.Get("MergeIssueTpSvnNotStamped");
        _ = Assert.Single(replace.Issues.Projection.Model!.Issues, item => item.Message?.Headline == headline);
        long warnings = replace.Issues.Projection.Model.WarningCount;
        ActiveSessionSnapshot before = replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession!;

        Assert.True(await replace.RequestCtrlRamBuildSettingsAsync());
        replace.SelectCtrlRamFirmwareVersionEditCommand.Execute(null);
        replace.StandardVersionEditor!.VersionText = "2A";
        replace.StandardVersionEditor.SubVersionText = "0C";
        (bool succeeded, CtrlRamAuthoringDraftState? edit) =
            await replace.TryCreateCtrlRamFirmwareVersionEditAsync(TestContext.Current.CancellationToken);
        Assert.True(succeeded);
        Assert.True(await replace.RequestCtrlRamBuildOutputDeliveryAsync(edit));
        host.Render();

        // The CtrlRAM dialog lists input warnings only, not the Issues snapshot.
        Assert.False(host.Shell.OutputDelivery.UsesIssueSnapshot);
        Assert.DoesNotContain(host.Shell.OutputDelivery.WarningRows,
            row => row.Role == headline || row.Detail.Contains(headline, StringComparison.Ordinal));
        host.Shell.OutputDelivery.CancelCommand.Execute(null);
        host.Render();

        ActiveSessionSnapshot after = replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession!;
        Assert.NotNull(replace.Issues.Projection.Model);
        Assert.NotEqual(before.AuthoringRevision, after.AuthoringRevision);
        _ = Assert.Single(replace.Issues.Projection.Model!.Issues, item => item.Message?.Headline == headline);
        Assert.Equal(warnings, replace.Issues.Projection.Model.WarningCount);
    }
}
