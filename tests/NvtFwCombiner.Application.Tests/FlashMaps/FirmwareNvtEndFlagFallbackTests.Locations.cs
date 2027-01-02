// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.FlashMaps;

public sealed partial class FirmwareNvtEndFlagFallbackTests
{
    /// <summary>The fallback notice retains the found marker range and nonblocking inspection metadata.</summary>
    [Fact]
    public void InspectionFallbackLocationFollowsFoundMarker()
    {
        CompiledInputArtifactInspectionResult result = CompiledInputArtifactInspectionService.Inspect(
            Composition(), "tp-input", NvtEndFlagTestData.Image());

        Assert.False(result.BlocksBuild);
        Assert.Equal(CompiledInputArtifactInspectionSeverity.Valid, result.Severity);
        Assert.Null(result.AdmissionIssue);
        CompiledInputArtifactInspectionFinding finding = Assert.Single(result.Findings);
        Assert.Equal(new CompiledInputArtifactFindingIdentity("tp-input-slot", "tp-input",
            FirmwareConfigMetadataReader.FallbackNoticeCode, new ByteRange(0x2FFC, 4), "tp-input"), finding.Identity);
        Assert.Equal(new CompositionIssueLocation("tp-input", "tp-input-slot", operationId: "tp-input",
            sourceRange: new ByteRange(0x2FFC, 4)), finding.ToLocation());
        Assert.Equal(CompositionIssueSeverity.Warning, finding.Severity);
        Assert.Equal(CompiledInputArtifactInspectionNextAction.None, finding.NextAction);
        Assert.Null(finding.DiagnosticEvidence);
        Assert.Equivalent(new CompositionIssue(FirmwareConfigMetadataReader.FallbackNoticeCode,
            "tp-input: NVT end flag found by TP-area fallback at 0x2FFC (artifact-local coordinates).",
            "tp-input", CompositionIssueSeverity.Warning), finding.Issue, strict: true);
    }

    /// <summary>The blocking zero count keeps its decoded byte rather than losing evidence during notice publication.</summary>
    [Fact]
    public void DeclaredZeroCountRetainsBlockingByteLocation()
    {
        byte[] image = NvtEndFlagTestData.Image(NvtEndFlagTestData.DeclaredMarker);
        image[0x3017] = 0;

        CompiledInputArtifactInspectionResult result = CompiledInputArtifactInspectionService.Inspect(
            Composition(), "tp-input", image);

        Assert.True(result.BlocksBuild);
        Assert.Equal(CompiledInputArtifactInspectionSeverity.Blocking, result.Severity);
        Assert.Equal(InputArtifactInspectionIssueCodes.TpChipCountRequired, result.IssueCode);
        Assert.Equal(new InputDiagnosticEvidence("tp-input", null, null, new ByteRange(0x3017, 1), null), result.DiagnosticEvidence);
        CompiledInputArtifactInspectionFinding finding = Assert.Single(result.Findings);
        Assert.Same(result.AdmissionIssue, finding.Issue);
        Assert.Same(result.DiagnosticEvidence, finding.DiagnosticEvidence);
        Assert.Equal(new CompositionIssueLocation("tp-input", "tp-input-slot", operationId: "tp-input",
            sourceRange: new ByteRange(0x3017, 1)), finding.ToLocation());
    }
}
