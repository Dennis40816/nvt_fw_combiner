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
            Assert.Equal(useChinese ? "輸入檔大小不符" : "Input size does not match", issue.Sentence);
            Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(), text =>
                text.IsEffectivelyVisible && text.Text == issue.Sentence);
            await FirmwareSlotCardAssertions.ErrorMarkerOnlyAsync(host.Window, slot, issue.Sentence, host.Render);
            if (useChinese)
            {
                FirmwareSlotCard card = Assert.Single(host.Window.GetVisualDescendants().OfType<FirmwareSlotCard>(),
                    control => ReferenceEquals(control.DataContext, slot) && control.IsEffectivelyVisible);
                Assert.DoesNotContain(card.GetVisualDescendants().Concat(host.Panel.GetVisualDescendants()).OfType<TextBlock>(), text =>
                    text.IsEffectivelyVisible && text.Text is { } value &&
                    (value.Contains("Input size does not match", StringComparison.Ordinal) ||
                        (value.Contains("length", StringComparison.OrdinalIgnoreCase) && !value.Contains("invalid-length-base.bin", StringComparison.Ordinal)) ||
                        value.Contains("selected BIN", StringComparison.Ordinal) || value.Contains("not accepted", StringComparison.Ordinal) ||
                        value.Contains("cannot", StringComparison.Ordinal) || value.Contains("does not", StringComparison.Ordinal)));
            }
            Assert.Equal(list.Model.ErrorCount, host.Model.ErrorCount);
            Assert.False(host.Shell.Replace.CanBuildReplace);
        }
    }

    /// <summary>One unreadable VN input replaces the generic workflow refusal in every displayed count.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnreadableVnHasOneBlockingEntryAndCount(bool chinese)
    {
        using var workspace = TempWorkspace.CreateShort();
        await using ReplaceOutputLayoutTestHost host = await ReplaceOutputLayoutTestHost.CreateAsync(workspace, chinese: chinese);
        host.Shell.WorkflowSession.SelectedIc = "NT51951";
        host.Shell.WorkflowSession.SelectedNumber = "single";
        host.Shell.Replace.SelectedReplaceMode = ExperienceIds.CtrlRamReplace;
        JsonElement fixture = CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", "nt51951-fw200-single-auto-prj-695-20260718");
        await host.Shell.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.ReplaceBase, Artifact("tp-input"), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-normal", Artifact("normal-ctrlram-input"), TestContext.Current.CancellationToken);
        await host.Shell.WorkflowSession.SetSlotFileAsync("replace-ctrlram-vn", workspace.PathFor("missing-vn.bin"), TestContext.Current.CancellationToken);
        await host.SettleAsync();
        foreach (bool useChinese in new[] { chinese, !chinese, chinese })
        {
            host.Shell.SelectedLanguage = useChinese ? "Traditional Chinese" : "English";
            host.Render();
            IssueListItem issue = Assert.Single(List(host).Model!.Issues, item => item.Severity == IssueListSeverity.Error);
            Assert.Equal(useChinese ? "無法讀取輸入檔" : "Input file cannot be read", issue.Sentence);
            Assert.Equal(["VN CtrlRAM"], issue.LocationChips);
            Assert.DoesNotContain(List(host).Model!.Issues, item => item.DetailLines.Contains(CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted));
            Assert.Equal(1, List(host).Model!.ErrorCount);
            Assert.Equal(1, host.Model.ErrorCount);
            string blocked = useChinese ? "有 1 個輸入問題阻擋 Build" : "Blocked by 1 input issue";
            Assert.Equal(blocked, host.Panel.FindControl<TextBlock>("LayoutIssues")!.Text);
            Assert.Equal(blocked, host.Shell.Replace.ReplaceReadinessStatus);
            Assert.False(host.Shell.Replace.CanBuildReplace);
        }
        // Without a specific input occurrence, the shared projection must retain the generic refusal.
        ActiveSessionSnapshot session = host.Shell.Replace.CaptureRunContext(ExperienceIds.CtrlRamReplace).AcceptedSession!;
        var identity = new CompositionIssueSnapshotIdentity(session.WorkflowId, session.SelectedRouteId,
            session.AuthoringRevision, session.ResolutionToken, CompositionIssueStage.Authoring);
        CompositionIssueSnapshot fallback = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, host.Shell.Replace.BuildAvailability), []);
        MergeIssueProjection projection = new();
        projection.Publish(fallback, host.Shell.Text);
        Assert.Contains(projection.Model!.Issues, item => item.DetailLines.Contains(CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted));

        string Artifact(string id)
        {
            return CanonicalGoldenTestData.ArtifactPath(CanonicalGoldenTestData.Artifact(fixture, id));
        }
    }

}
