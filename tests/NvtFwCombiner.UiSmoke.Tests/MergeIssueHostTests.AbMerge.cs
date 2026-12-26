// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.InputInspection;
using Avalonia.VisualTree;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class MergeIssueHostTests
{
    /// <summary>AB pre-compilation errors localize once, open producer-declared source ranges, and recover after correction.</summary>
    [AvaloniaTheory]
    [InlineData(0, 1, 0x97, 0x97, "single", "firmware-config.chip-count-required", "tp-a-input")]
    [InlineData(1, 0, 0x97, 0x97, "single", "firmware-config.chip-count-required", "tp-b-input")]
    [InlineData(1, 1, 0x97, 0x97, "single", "firmware-config.chip-count-unreadable", "tp-a-input")]
    [InlineData(1, 1, 0x97, 0x97, "single", "firmware-config.chip-count-unreadable", "tp-b-input")]
    [InlineData(2, 3, 0x97, 0x97, "cascade", "AB_TP_TOPOLOGY_MISMATCH", "tp-b-input")]
    [InlineData(2, 2, 0x97, 0x97, "single", "AB_TP_TOPOLOGY_SELECTION_MISMATCH", null)]
    [InlineData(1, 1, 0x97, 0x84, "single", "AB_FORMAT_MISMATCH", null)]
    [InlineData(1, 1, 0x97, 0x97, "single", "AB_FORMAT_PRIMARY_INVALID", "tp-a-input")]
    [InlineData(1, 1, 0x97, 0x97, "single", "AB_FORMAT_PRIMARY_INVALID", "tp-b-input")]
    public async Task AbMergeBlockingIssuesAreLocalizedAndWithdrawAfterCorrection(
        byte countA, byte countB, byte formatA, byte formatB, string topology, string code, string? sourceId)
    {
        ArgumentNullException.ThrowIfNull(code);
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadAbAsync("NT51950", "nt51950-ab-osd-d03t02-20260924");
        FirmwareSlotViewModel a = host.Shell.Merge.MergeSlots.Single(slot => slot.SlotId == "tp-a-input");
        FirmwareSlotViewModel b = host.Shell.Merge.MergeSlots.Single(slot => slot.SlotId == "tp-b-input");
        string originalA = a.FilePath!;
        string originalB = b.FilePath!;
        byte[] bytesA = await File.ReadAllBytesAsync(originalA, TestContext.Current.CancellationToken);
        byte[] bytesB = await File.ReadAllBytesAsync(originalB, TestContext.Current.CancellationToken);
        bytesA[0x36017] = countA;
        bytesB[0x36017] = countB;
        bytesA[0x2220C] = formatA;
        bytesB[0x2220C] = formatB;
        if (code == "firmware-config.chip-count-unreadable")
        {
            (sourceId == a.SlotId ? bytesA : bytesB)[0x36FFC] = 0xFF;
        }
        if (code == "AB_FORMAT_PRIMARY_INVALID")
        {
            byte[] invalid = sourceId == a.SlotId ? bytesA : bytesB;
            invalid[0x22200] = 0x02;
            invalid[0x22201] = 0xFC;
        }
        host.Shell.WorkflowSession.SelectedNumber = topology;
        await host.Shell.WorkflowSession.SetSlotFileAsync(a.SlotId,
            workspace.Write("blocking-a.bin", bytesA), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync(b.SlotId,
            workspace.Write("blocking-b.bin", bytesB), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        string[] loadedStates = SlotStates(host);

        foreach (bool chinese in new[] { false, true, false })
        {
            host.Shell.SelectedLanguage = chinese ? "Traditional Chinese" : "English";
            host.Render();
            // Card Error/readiness and Build blocking stay as loaded, regardless of the internal health projection.
            Assert.Equal(loadedStates, SlotStates(host));
            bool primary = code == "AB_FORMAT_PRIMARY_INVALID";
            string name = sourceId == a.SlotId ? "TPA" : "TPB";
            string sentence = primary ? chinese ? $"{name} 的 FW 版本與反碼對不上。" : $"{name} firmware version and its complement do not match."
                : AbBlockingSentence(code, chinese);
            MergeIssueProjection projection = host.Shell.Merge.Issues.Projection;
            Assert.False(host.Shell.Merge.CanBuildMerge);
            Assert.False(host.Window.BuildPart<Button>("Merge", "BuildButton").IsEnabled);
            IssueList list = Named<IssueList>(host, "MergeIssues");
            Assert.Same(projection.Model, list.Model);
            IssueListItem item = Assert.Single(list.Model!.Issues);
            Assert.Equal(code, Assert.Single(item.DetailLines));
            Assert.Equal(IssueListSeverity.Error, item.Severity);
            Assert.Equal(1, item.OccurrenceCount);
            // A pair diagnostic blocks both TP cards but is one issue in the list and in the output summary.
            // The cascade count mismatch also blocks DP_AB through the selection readiness.
            Assert.Equal(1, host.Model.ErrorCount);
            Assert.Equal(sentence, item.Sentence);
            Assert.DoesNotContain(code, item.Sentence, StringComparison.Ordinal);
            if (sourceId is not null && !primary)
            {
                string[] inputs = code == "AB_TP_TOPOLOGY_MISMATCH"
                    ? ["DP_AB BIN", a.Title, b.Title] : [(sourceId == a.SlotId ? a : b).Title];
                Assert.Equal(inputs, item.LocationChips.Take(inputs.Length));
            }
            CompiledInputArtifactInspectionFinding[] findings = [.. new[] { a, b }
                .SelectMany(static slot => slot.CurrentInspectionProjection!.AuthoringCompilationFindings)
                .Where(finding => finding.Identity.IssueCode == code && finding.Identity.SourceRange is not null)];
            Assert.Equal(primary ? 0 : findings.Length, item.HexLocations.Count);
            if (primary)
            {
                Assert.Empty(item.LocationChips);
                Assert.Equal(chinese ? "版本是 02，反碼應為 FD，讀到 FC" : "Version is 02. The complement should be FD but is FC", item.Message!.ValueSentence);
            }
            Assert.Equal(code == "firmware-config.chip-count-unreadable", findings.Length == 0);
            list.SelectedKey = item.Key;
            list.BringIntoView();
            host.Render();
            Button row = SelectedRow(list);
            string visible = string.Join(Environment.NewLine, row.GetVisualDescendants().OfType<TextBlock>()
                .Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text));
            foreach (string internalId in new[] { "tp-a-input", "tp-b-input", "dp-input", "tp-input", "input-space", "output-image" })
            {
                Assert.DoesNotContain(internalId, visible, StringComparison.Ordinal);
            }
            if (chinese) { Assert.DoesNotContain("Single IC", visible, StringComparison.Ordinal); }
            Assert.Contains(row.GetVisualDescendants().OfType<TextBlock>(), text =>
                text.IsEffectivelyVisible && text.Text == sentence);
            Button[] eyes = [.. row.GetVisualDescendants().OfType<Button>().Where(button =>
                button.IsEffectivelyVisible && AutomationProperties.GetAutomationId(button) == "IssueList.ViewInHex")];
            Assert.Equal(findings.Length, eyes.Length);
            for (int index = 0; index < eyes.Length; index++)
            {
                eyes[index].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                host.Render();
                IssueHexRangeViewModel dialog = Assert.IsType<IssueHexRangeViewModel>(projection.HexDialog);
                Assert.Equal(primary ? new ByteRange(0x22200, 16) : findings[index].Identity.SourceRange, dialog.Range);
                if (primary)
                {
                    Assert.Equal([0x22200L, 0x22201L], dialog.Marks.Select(mark => mark.Address));
                    Assert.Equal([false, true], dialog.Marks.Select(mark => mark.IsError));
                    Assert.Equal(16, Assert.Single(dialog.ViewportSnapshot.Rows).Cells.Count);
                    Assert.Equal("FC", item.Message!.EmphasizedValue);
                }
                Assert.Equal(dialog.Range.Start, dialog.ViewportSnapshot.SelectedAddress);
                if (!primary) { Assert.Contains(AuthoringByteRangeCodec.FormatHalfOpenRange(dialog.Range), string.Join(" ", item.LocationChips), StringComparison.Ordinal); }
                Assert.Same((findings[index].Identity.SlotId == a.SlotId ? a : b)
                    .CurrentInspectionProjection!.Capture, dialog.Capture);
                projection.CloseHex();
                host.Render();
            }
            Assert.False(projection.IsHexDialogOpen);
            foreach (FirmwareSlotViewModel slot in host.Shell.Merge.MergeSlots)
            {
                Assert.DoesNotContain(code, slot.InputInspectionStatus, StringComparison.Ordinal);
                Assert.DoesNotContain(code, slot.SemanticStateText, StringComparison.Ordinal);
                bool belongs = slot.SlotId != "dp-ab-input" &&
                    ((code.StartsWith("AB_", StringComparison.Ordinal) && code != "AB_FORMAT_PRIMARY_INVALID") || slot.SlotId == sourceId);
                if (belongs)
                {
                    await FirmwareSlotCardAssertions.ErrorMarkerOnlyAsync(host.Window, slot, sentence, host.Render);
                }
                else
                {
                    // DP_AB retains its producer-declared blocked readiness without copying the Issues sentence.
                    if (code == "AB_TP_TOPOLOGY_MISMATCH")
                    {
                        Assert.True(slot.IsSemanticStateError);
                    }
                    else
                    {
                        Assert.DoesNotContain(sentence, slot.SemanticStateText, StringComparison.Ordinal);
                    }
                    Assert.Empty(slot.InputAuthoringIssues);
                }
            }
        }

        host.Shell.WorkflowSession.SelectedNumber = "single";
        await host.Shell.WorkflowSession.SetSlotFileAsync(a.SlotId, originalA, TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync(b.SlotId, originalB, TestContext.Current.CancellationToken);
        await host.SettleAsync();
        Assert.DoesNotContain(host.Shell.Merge.Issues.Projection.Model?.Issues ?? [], item => item.DetailLines[0] == code);
        Assert.True(host.Shell.Merge.CanBuildMerge);
        Assert.True(host.Window.BuildPart<Button>("Merge", "BuildButton").IsEnabled);
    }

    /// <summary>Changing authoring context or clearing the offending input withdraws old AB rows.</summary>
    [AvaloniaTheory]
    [InlineData("mode")]
    [InlineData("ic")]
    [InlineData("clear")]
    public async Task AbMergeContextChangesWithdrawBlockingIssues(string change)
    {
        using TempWorkspace workspace = TempWorkspace.CreateShort();
        await using MergeOutputLayoutTestHost host = await MergeOutputLayoutTestHost.CreateAsync(workspace);
        await host.LoadAbAsync("NT51950", "nt51950-ab-osd-d03t02-20260924");
        FirmwareSlotViewModel a = host.Shell.Merge.MergeSlots.Single(slot => slot.SlotId == "tp-a-input");
        byte[] bytes = await File.ReadAllBytesAsync(a.FilePath!, TestContext.Current.CancellationToken);
        bytes[0x36017] = 0;
        await host.Shell.WorkflowSession.SetSlotFileAsync(a.SlotId,
            workspace.Write("zero-a.bin", bytes), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        const string code = "firmware-config.chip-count-required";
        Assert.Equal(code, Assert.Single(host.Shell.Merge.Issues.Projection.Model!.Issues).DetailLines[0]);
        switch (change)
        {
            case "mode": host.Shell.Merge.SelectedMergeMode = ExperienceIds.StandardMerge; break;
            case "ic": host.Shell.WorkflowSession.SelectedIc = "NT51929"; break;
            default: await host.Shell.WorkflowSession.ClearSlotFileAsync(a.SlotId, TestContext.Current.CancellationToken); break;
        }
        await host.SettleAsync();
        Assert.DoesNotContain(host.Shell.Merge.Issues.Projection.Model?.Issues ?? [], item => item.DetailLines[0] == code);
    }

    private static string[] SlotStates(MergeOutputLayoutTestHost host)
    {
        return [.. host.Shell.Merge.MergeSlots.Select(static slot => string.Join('|', slot.SlotId, slot.InputInspectionSeverity, slot.SemanticState,
            slot.BlocksBuild, slot.SelectionReadinessState, slot.InputAuthoringIssues.Count))];
    }

    private static string AbBlockingSentence(string code, bool chinese)
    {
        return (code, chinese) switch
        {
            ("firmware-config.chip-count-required", false) => "The TP IC Count must be positive.",
            ("firmware-config.chip-count-required", true) => "TP IC 數量必須是正整數。",
            ("firmware-config.chip-count-unreadable", false) => "The TP IC Count cannot be read.",
            ("firmware-config.chip-count-unreadable", true) => "無法讀取 TP IC 數量。",
            ("AB_TP_TOPOLOGY_MISMATCH", false) => "TPA and TPB have different IC Counts.",
            ("AB_TP_TOPOLOGY_MISMATCH", true) => "TPA 與 TPB 的 IC 數量不同。",
            ("AB_TP_TOPOLOGY_SELECTION_MISMATCH", false) => "The selected topology does not match the TP IC Counts.",
            ("AB_TP_TOPOLOGY_SELECTION_MISMATCH", true) => "所選拓撲與 TP IC 數量不符。",
            ("AB_FORMAT_MISMATCH", false) => "TPA and TPB use different Event Buffer Formats",
            ("AB_FORMAT_MISMATCH", true) => "TPA 與 TPB 的 Event Buffer Format 不同",
            _ => throw new ArgumentOutOfRangeException(nameof(code)),
        };
    }
}
