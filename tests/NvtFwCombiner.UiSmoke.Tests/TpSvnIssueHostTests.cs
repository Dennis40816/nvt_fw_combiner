// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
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
    }
}
