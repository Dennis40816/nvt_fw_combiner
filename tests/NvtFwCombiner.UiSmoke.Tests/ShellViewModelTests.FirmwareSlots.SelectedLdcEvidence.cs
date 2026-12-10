// Copyright (c) 2026. All rights reserved.

using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.UiSmoke.Tests;

public sealed partial class FirmwareInspectionSlotTests
{
    /// <summary>
    /// The Standard page badge and output notice disclose a selected NT51951 LDC with the same
    /// execution evidence that admission and the run summary report.
    /// </summary>
    [Fact]
    public async Task SelectedNt51951LdcPageEvidenceMatchesExecutionEvidence()
    {
        using StandardMergeGoldenManifest golden = StandardMergeGoldenManifest.Load();
        using TempWorkspace workspace = TempWorkspace.Create("nvt-fw-combiner-ui-nt51951-ldc-evidence");
        JsonElement inputs = golden.CaseByIc("51951").GetProperty("inputs");
        MainWindowViewModel viewModel = PresentationTestHost.CreateViewModel();
        viewModel.ShowMergeCommand.Execute(null);
        viewModel.WorkflowSession.SelectedIc = "NT51951";
        await viewModel.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeDp,
            golden.ManifestPath(inputs.GetProperty("dp-input")), TestContext.Current.CancellationToken);
        await viewModel.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeTp,
            golden.ManifestPath(inputs.GetProperty("tp-input")), TestContext.Current.CancellationToken);

        Assert.False(viewModel.Merge.IsSelectedMergeUnverified);
        Assert.Empty(viewModel.Merge.OutputVerificationNotice);

        byte[] ldc = new byte[0x5D000];
        Array.Fill(ldc, (byte)0xFF);
        await viewModel.WorkflowSession.SetSlotFileAsync(CompositionSlotIds.MergeLdc,
            workspace.Write("ldc.bin", ldc), TestContext.Current.CancellationToken);

        ActiveSessionSnapshot session = Assert.IsType<ActiveSessionSnapshot>(viewModel.Merge.CurrentIssueSession);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(session.ExactCapability);
        CapabilityWorkflowReadiness readiness = Assert.IsType<CapabilityWorkflowReadiness>(
            viewModel.Merge.SelectedMergeWorkflowReadiness);
        CapabilityRunSummary summary = Assert.IsType<CapabilityRunSummary>(CapabilityRunSummary.FromResolvedCapability(capability));
        Assert.Equal(CapabilityEvidenceStatus.DirectGolden, capability.Evidence.Value);
        Assert.Equal(CapabilityEvidenceStatus.ContractOnly, readiness.EvidenceStatus);
        Assert.Equal(summary.Evidence, readiness.EvidenceStatus);
        Assert.Equal(CapabilityAdmissionSnapshot.FromResolvedCapability(capability, session.AuthoringRevision).EvidenceStatus,
            readiness.EvidenceStatus);
        Assert.True(viewModel.Merge.IsSelectedMergeUnverified);
        Assert.Equal("This output has no independent Golden result.", viewModel.Merge.OutputVerificationNotice);
        Assert.Equal("Unverified", viewModel.Merge.ModeEvidence.Label);
    }
}
