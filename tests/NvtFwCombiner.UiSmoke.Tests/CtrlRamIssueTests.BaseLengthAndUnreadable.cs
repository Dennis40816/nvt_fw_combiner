// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.Presentation.Avalonia.Views;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class CtrlRamIssueTests
{
    /// <summary>Item 26 keeps a localized marker while recording the missing typed accepted-length evidence.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvalidBaseLengthKeepsLocalizedMarkerAndRecordsEvidenceGap(bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(
            workspace, 1920, 1080, chinese: chinese);
        await host.LoadCtrlRamAsync();
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", "nt51950-fw200-single-auto-prj-676-20260717");
        byte[] reference = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "tp-input")));
        Array.Resize(ref reference, reference.Length + 1);
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            workspace.Write("invalid-length-base.bin", reference), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        FirmwareSlotViewModel slot = host.Shell.Replace.ReplaceBaseSlot;
        Assert.Null(slot.CurrentInspectionProjection!.InputSlotStatus);
        CompiledInputArtifactInspectionFinding finding = Assert.Single(slot.CurrentInspectionProjection.AuthoringCompilationFindings,
            item => item.Identity.IssueCode == CompositionIssueCodes.InputAddressSpaceLengthMismatch);
        Assert.Equal(reference.LongLength, finding.DiagnosticEvidence!.ActualLength);
        Assert.Null(finding.DiagnosticEvidence.RequiredEndExclusive);
        foreach (bool useChinese in new[] { chinese, !chinese, chinese })
        {
            host.Shell.SelectedLanguage = useChinese ? "Traditional Chinese" : "English";
            host.Render();
            IssueList list = List(host);
            IssueListItem issue = Assert.Single(list.Model!.Issues,
                item => item.DetailLines[0] == CompositionIssueCodes.InputAddressSpaceLengthMismatch);
            list.SelectedKey = issue.Key;
            host.Render();
            Assert.Equal(useChinese ? "輸入檔大小不符。" : "The Input size does not match.", issue.Sentence);
            Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(), text =>
                text.IsEffectivelyVisible && text.Text == issue.Sentence);
            await FirmwareSlotCardAssertions.ErrorMarkerOnlyAsync(host.Window, slot, issue.Sentence, host.Render);
            if (useChinese)
            {
                FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
                    control => ReferenceEquals(control.DataContext, slot) && control.IsEffectivelyVisible);
                Assert.DoesNotContain(card.GetVisualDescendants().Concat(host.Panel.GetVisualDescendants()).OfType<TextBlock>()
                    .Where(static text => text.IsEffectivelyVisible).Select(static text => text.Text ?? string.Empty), value =>
                    value.Contains("The Input size does not match.", StringComparison.Ordinal) ||
                    (value.Contains("length", StringComparison.OrdinalIgnoreCase) && !value.Contains("invalid-length-base.bin", StringComparison.Ordinal)) ||
                    value.Contains("selected BIN", StringComparison.Ordinal) || value.Contains("not accepted", StringComparison.Ordinal) ||
                    value.Contains("cannot", StringComparison.Ordinal) || value.Contains("does not", StringComparison.Ordinal));
            }
            Assert.Equal(list.Model.ErrorCount, host.Model.ErrorCount);
            Assert.Null(host.Model.Notice);
            string blocked = host.Shell.Text.FormatBlockedByInputIssues(list.Model.ErrorCount);
            Assert.Equal(blocked, host.Panel.FindControl<TextBlock>("LayoutIssues")!.Text);
            Assert.Equal(string.Join(Environment.NewLine, blocked, host.Shell.Text.FileFact("invalid-length-base.bin"), host.Shell.Text.Get("MemoryReviewIssues")),
                host.Shell.Replace.ReplaceReadinessStatus);
            Assert.False(host.Shell.Replace.CanBuildReplace);
        }
    }

    /// <summary>Unreadable CtrlRAM inputs replace the generic refusal and share their count after layout withdrawal.</summary>
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task UnreadableInputsShareBlockingEntriesAndCounts(bool chinese, bool normalUnreadable)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        host.Shell.WorkflowSession.SelectedIc = "NT51951";
        host.Shell.WorkflowSession.SelectedNumber = "single";
        host.Shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", "nt51951-fw200-single-auto-prj-695-20260718");
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase, Artifact("tp-input"), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-normal",
            normalUnreadable ? workspace.PathFor("missing-normal.bin") : Artifact("normal-ctrlram-input"), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-vn", workspace.PathFor("missing-vn.bin"), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        foreach (bool useChinese in new[] { chinese, !chinese, chinese })
        {
            host.Shell.SelectedLanguage = useChinese ? "Traditional Chinese" : "English";
            host.Render();
            int count = normalUnreadable ? 2 : 1;
            IssueListItem[] errors = [.. List(host).Model!.Issues.Where(item => item.Severity == IssueListSeverity.Error)];
            Assert.Equal(count, errors.Sum(static issue => issue.OccurrenceCount));
            Assert.All(errors, issue => Assert.Equal(useChinese ? "無法讀取所選 BIN。" : "The selected BIN could not be read.", issue.Sentence));
            Assert.Equal(normalUnreadable ? ["Normal CtrlRAM", "VN CtrlRAM"] : ["VN CtrlRAM"],
                errors.SelectMany(static issue => issue.LocationChips).Order(StringComparer.Ordinal));
            Assert.DoesNotContain(List(host).Model!.Issues, item => item.DetailLines.Contains(CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted));
            Assert.Equal(count, List(host).Model!.ErrorCount);
            Assert.Equal(count, host.Model.ErrorCount);
            string blocked = useChinese ? $"有 {count} 個輸入問題阻擋 Build"
                : normalUnreadable ? "Blocked by 2 input issues" : "Blocked by 1 input issue";
            Assert.Equal(blocked, host.Panel.FindControl<TextBlock>("LayoutIssues")!.Text);
            string names = normalUnreadable ? "missing-normal.bin, missing-vn.bin" : "missing-vn.bin";
            Assert.Equal(string.Join(Environment.NewLine, blocked, host.Shell.Text.FileFact(names), host.Shell.Text.Get("MemoryReviewIssues")),
                host.Shell.Replace.ReplaceReadinessStatus);
            Assert.Null(host.Model.Layout);
            Assert.Null(host.Model.Context.Pending);
            Assert.Null(host.Model.Notice);
            foreach (FirmwareSlotViewModel slot in host.Shell.Replace.ReplaceSlots.Where(slot =>
                slot.SlotId == "replace-ctrlram-vn" || (normalUnreadable && slot.SlotId == "replace-ctrlram-normal")))
            {
                await FirmwareSlotCardAssertions.ErrorMarkerOnlyAsync(host.Window, slot, errors[0].Sentence, host.Render);
            }
            Assert.False(host.Shell.Replace.CanBuildReplace);
        }
        // Without a specific input occurrence, the shared projection must retain the generic refusal.
        ActiveSessionSnapshot session = host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession!;
        var identity = new CompositionIssueSnapshotIdentity(session.WorkflowId, session.SelectedRouteId,
            session.AuthoringRevision, session.ResolutionToken, CompositionIssueStage.Authoring);
        CompositionIssueSnapshot fallback = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, host.Shell.Replace.BuildAvailability), []);
        MergeIssueProjection projection = new();
        projection.Present(fallback, host.Shell.Text);
        Assert.Contains(projection.Model!.Issues, item => item.DetailLines.Contains(CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted));

        string Artifact(string id)
        {
            return CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, id));
        }
    }

    /// <summary>An open Base-length row stays open through the late startup refresh and a language switch.</summary>
    [AvaloniaFact]
    public async Task OpenFindingSurvivesRefreshWhileStillListed()
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, 1280, 1000);
        await host.LoadCtrlRamAsync();
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", "nt51950-fw200-single-auto-prj-676-20260717");
        byte[] reference = File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, "tp-input")));
        Array.Resize(ref reference, reference.Length + 1);
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase,
            workspace.Write("invalid-length-base.bin", reference), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        await host.Window.StartupWork.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
        host.Render();
        Assert.Null(host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession);
        IssueList list = List(host);
        string key = Assert.Single(list.Model!.Issues,
            item => item.DetailLines[0] == CompositionIssueCodes.InputAddressSpaceLengthMismatch).Key;
        list.SelectedKey = key;
        host.Render();
        // The same refresh a late startup stage runs.
        await host.Shell.MessageCenter.RefreshAfterStartupAsync(TestContext.Current.CancellationToken);
        host.Render();
        AssertOpen();
        host.Shell.SelectedLanguage = "Traditional Chinese";
        host.Render();
        AssertOpen();

        void AssertOpen()
        {
            Assert.Equal(key, list.SelectedKey);
            Assert.Equal(key, host.Shell.Replace.Issues.Projection.SelectedKey);
            Button row = Assert.Single(list.GetVisualDescendants().OfType<Button>(), button => (button.CommandParameter as string) == key);
            Assert.Contains("selected", row.Classes);
            Assert.Contains(CompositionIssueCodes.InputAddressSpaceLengthMismatch,
                Assert.IsType<string>(ToolTip.GetTip(row)), StringComparison.Ordinal);
            Assert.DoesNotContain(row.GetVisualDescendants().OfType<TextBlock>(), text =>
                text.IsEffectivelyVisible && text.Text == CompositionIssueCodes.InputAddressSpaceLengthMismatch);
        }
    }
}
