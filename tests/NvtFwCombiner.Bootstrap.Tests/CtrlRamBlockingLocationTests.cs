// Copyright (c) 2026 Dennis Liu. All rights reserved.
using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>CtrlRAM refusal locations come from the original source contracts without tightening admission.</summary>
public sealed partial class CtrlRamBlockingLocationTests
{
    /// <summary>The selected Common FW profile identifies the unsupported Number in the blocking issue.</summary>
    [Fact]
    public void CtrlRamUnsupportedNumberNamesTheSelectedPostbuildProfile()
    {
        byte[] reference = Nt51925CtrlRamCountTests.CreateReference(1, 1, 0x30000);

        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = Context(
            "NT51925", "0", reference, "replace-ctrlram-vn", new byte[0x120]);

        CompositionIssue issue = Assert.Single(context.ValidationIssues, static item =>
            item.Code == "replace.ctrlram.ic-number-unsupported");
        Assert.Equal("number", issue.OperationId);
        Assert.Equal("IC number selection '0' is not supported by postbuild profile 'nfc.nt51925.ctrlram-postbuild-fw1.4.1'.",
            issue.Message);
    }

    /// <summary>A nonzero source-offset failure points at the exact block, rather than its firmware destination.</summary>
    [Fact]
    public void NonzeroOffsetPublishesExactSourceBlock()
    {
        byte[] reference = Reference("nt51927-3chip-self-20260705");
        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = Context("NT51927", "3", reference,
            "replace-ctrlram-nf", new byte[8]);
        CompiledInputArtifactInspectionFinding finding = Assert.Single(context.Findings,
            static finding => finding.Identity.IssueCode == CompositionIssueCodes.InputAddressSpaceLengthMismatch);
        Assert.Equal(new CompositionIssueLocation("replace-ctrlram-nf", "replace-ctrlram-nf",
            operationId: "replace-ctrlram-nf", sourceRange: new ByteRange(0xFD0, 0xFC0)), finding.ToLocation());
        Assert.Same(Assert.Single(context.ValidationIssues), finding.Issue);
        Assert.Contains("nonzero source offset", finding.Issue!.Message, StringComparison.Ordinal);
    }

    /// <summary>Partial active records include their full required prefix, including the preserved tail.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(0x910)]
    [InlineData(0x13FF)]
    public void ShortRecordPublishesCompleteActivePrefix(int length)
    {
        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = Context("NT51951", "cascade",
            Reference("nt51951-fw200-cascade2-auto-prj-599-20260731"), "replace-ctrlram-diff", new byte[length]);
        CompiledInputArtifactInspectionFinding finding = Assert.Single(context.Findings);
        Assert.Equal(new ByteRange(0, 0x1400), finding.ToLocation().SourceRange);
        Assert.Equal("replace-ctrlram-diff", finding.ToLocation().AddressSpaceId);
        Assert.Equal(length, finding.DiagnosticEvidence!.ActualLength);
        Assert.Equal(0x1400, finding.DiagnosticEvidence.RequiredEndExclusive);
        Assert.Contains("complete active records", finding.Issue!.Message, StringComparison.Ordinal);
        Assert.Same(Assert.Single(context.ValidationIssues), finding.Issue);
    }

    /// <summary>An empty selected source retains its refusal without a made-up byte range.</summary>
    [Fact]
    public void EmptySourceKeepsNoRange()
    {
        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = Context("NT51951", "cascade",
            Reference("nt51951-fw200-cascade2-auto-prj-599-20260731"), "replace-ctrlram-diff", []);
        CompiledInputArtifactInspectionFinding finding = Assert.Single(context.Findings);
        Assert.Null(finding.ToLocation().SourceRange);
        Assert.Equal(0, finding.DiagnosticEvidence!.ActualLength);
        Assert.Contains("must not be empty", finding.Issue!.Message, StringComparison.Ordinal);
    }

    /// <summary>A count-invariant source with offset zero still accepts a short nonempty prefix.</summary>
    [Fact]
    public void LegalShortSourceRemainsLegal()
    {
        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = Context("NT51927", "3",
            Reference("nt51927-3chip-self-20260705"), "replace-ctrlram-vn", [0xA5]);
        Assert.DoesNotContain(context.ValidationIssues, static issue => issue.Code == CompositionIssueCodes.InputAddressSpaceLengthMismatch);
        Assert.Empty(context.Findings);
        Assert.Equal(1, context.SelectedSourceLengths["vn"]);
    }

    /// <summary>Zero-count rejection before a derived command plan still retains the canonical byte.</summary>
    [Fact]
    public void DerivedZeroCountRetainsBaseByteBeforePlanResolution()
    {
        byte[] reference = Reference("nt51951-fw200-cascade2-auto-prj-599-20260731");
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(reference, out FirmwareConfigMetadata metadata));
        reference[checked((int)metadata.StructureStart + FirmwareConfigLayout.ChipNumberOffset)] = 0;
        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = Context("NT51951", "cascade", reference,
            "replace-ctrlram-diff", new byte[0x1400]);
        CompiledInputArtifactInspectionFinding finding = Assert.Single(context.Findings);
        Assert.Equal(InputArtifactInspectionIssueCodes.TpChipCountRequired, finding.Issue!.Code);
        Assert.Equal(new ByteRange(metadata.StructureStart + FirmwareConfigLayout.ChipNumberOffset, 1), finding.ToLocation().SourceRange);
        Assert.Equal(CompositionAddressSpaceIds.ReferenceBase, finding.ToLocation().AddressSpaceId);
        Assert.Equal(CompositionSlotIds.ReplaceBase, finding.ToLocation().SlotId);
    }

    /// <summary>Base capacity failures identify the complete required source view without changing the refusal.</summary>
    [Fact]
    public void ShortBasePublishesRequiredCapacity()
    {
        byte[] original = Reference("nt51927-3chip-self-20260705");
        Assert.True(FirmwareConfigMetadataReader.TryReadBackup(original, out FirmwareConfigMetadata metadata));
        byte[] reference = new byte[0x2000];
        original.AsSpan(0, 0x100).CopyTo(reference);
        original.AsSpan(checked((int)metadata.StructureStart), 0x1000).CopyTo(reference.AsSpan(0x1000));
        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = Context("NT51927", "3", reference,
            "replace-ctrlram-vn", [0xA5]);
        CompiledInputArtifactInspectionFinding finding = Assert.Single(context.Findings);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, finding.Issue!.Code);
        // NT51927 3-chip postbuild catalog: its Base block copies firmware [0, 217088); no other block ends later.
        const long RequiredCapacity = 0x35000;
        Assert.Contains($"required at least {RequiredCapacity} bytes", finding.Issue.Message, StringComparison.Ordinal);
        Assert.Equal(CompositionAddressSpaceIds.ReferenceBase, finding.ToLocation().AddressSpaceId);
        Assert.Equal(CompositionSlotIds.ReplaceBase, finding.ToLocation().SlotId);
        Assert.Equal(0x2000, finding.DiagnosticEvidence!.ActualLength);
        Assert.Equal(RequiredCapacity, finding.DiagnosticEvidence.RequiredEndExclusive);
        Assert.Equal(new ByteRange(0, RequiredCapacity), finding.ToLocation().SourceRange);
    }

    /// <summary>Unmatched Base capacity and short DiffDLM both survive slot filtering and still refuse the session.</summary>
    [Fact]
    public void UnmatchedBaseCapacityAndShortDiffDlmPublishBothFindings()
    {
        byte[] reference = new byte[0x40000];
        Reference("nt51951-fw200-cascade2-auto-prj-599-20260731").CopyTo(reference, 0);
        byte[] diffDlm = new byte[8];
        const string diffSlot = "replace-ctrlram-diff";
        BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext context = Context(
            "NT51951", "cascade", reference, diffSlot, diffDlm);

        Assert.Equal(2, context.Findings.Count);
        CompiledInputArtifactInspectionFinding baseFinding = Assert.Single(context.Findings,
            static finding => finding.Identity.SlotId == CompositionSlotIds.ReplaceBase);
        CompiledInputArtifactInspectionFinding diffFinding = Assert.Single(context.Findings,
            static finding => finding.Identity.SlotId == diffSlot);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, baseFinding.Identity.IssueCode);
        Assert.Equal(new CompositionIssueLocation(CompositionAddressSpaceIds.ReferenceBase,
            CompositionSlotIds.ReplaceBase, operationId: CompositionSlotIds.ReplaceBase), baseFinding.ToLocation());
        // NT51951 declares a reference envelope, so the exact template lengths are not attached as a closed set.
        Assert.Equal(new InputDiagnosticEvidence(CompositionAddressSpaceIds.ReferenceBase,
            reference.LongLength, null, null, null), baseFinding.DiagnosticEvidence);
        Assert.Same(Assert.Single(context.ValidationIssues,
            static issue => issue.OperationId == CompositionSlotIds.ReplaceBase), baseFinding.Issue);
        Assert.Contains("accepted exact reference lengths are 0x37000 / 0x80000", baseFinding.Issue!.Message,
            StringComparison.Ordinal);
        Assert.Equal(CompositionIssueCodes.InputAddressSpaceLengthMismatch, diffFinding.Identity.IssueCode);
        Assert.Equal(new ByteRange(0, 0x1400), diffFinding.ToLocation().SourceRange);
        Assert.Same(Assert.Single(context.ValidationIssues,
            static issue => issue.OperationId == diffSlot), diffFinding.Issue);

        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = "base.bin",
            [diffSlot] = "diffdlm.bin",
        };
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = reference,
            [diffSlot] = diffDlm,
        };
        IReadOnlyList<FirmwareInspectionSnapshotResult> snapshots = BuiltInFirmwareInspection.InspectFirmwareBatch(
            BootstrapTestHost.Canonical, "NT51951", FirmwareInspectionWorkflow.CtrlRamReplace,
            [
                new FirmwareInspectionSnapshotInput(CompositionSlotIds.ReplaceBase, paths[CompositionSlotIds.ReplaceBase],
                    CtrlRamRequest: new CtrlRamInspectionRequest("cascade"),
                    AddressSpaceId: CompositionAddressSpaceIds.ReferenceBase),
                new FirmwareInspectionSnapshotInput(diffSlot, paths[diffSlot], AddressSpaceId: diffSlot),
            ],
            path => path == paths[CompositionSlotIds.ReplaceBase] ? reference : diffDlm);

        Assert.Equivalent(baseFinding, Assert.Single(Assert.Single(snapshots,
            static snapshot => snapshot.InspectionId == CompositionSlotIds.ReplaceBase).Inspection.AuthoringCompilationFindings), strict: true);
        Assert.Equivalent(diffFinding, Assert.Single(Assert.Single(snapshots,
            static snapshot => snapshot.InspectionId == diffSlot).Inspection.AuthoringCompilationFindings), strict: true);
        CtrlRamAuthoringSessionPreparation preparation = BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            new AuthoringSessionState(ExperienceIds.CtrlRamReplace), "NT51951", "cascade", paths, bytes);
        Assert.Null(preparation.AcceptedSession);
        Assert.False(preparation.Succeeded);
        Assert.Contains(preparation.Issues, static issue =>
            issue.Code == CompositionIssueCodes.InputAddressSpaceLengthMismatch && issue.OperationId == CompositionSlotIds.ReplaceBase);
        Assert.Contains(preparation.Issues, static issue =>
            issue.Code == CompositionIssueCodes.InputAddressSpaceLengthMismatch && issue.OperationId == diffSlot);
    }

    private static BuiltInCtrlRamAuthoringAdapter.CtrlRamReplaceRunContext Context(
        string ic, string number, byte[] reference, string slot, byte[] source,
        IBuiltInFirmwareSource? firmwareSource = null)
    {
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = "base.bin",
            [slot] = "replacement.bin",
        };
        Dictionary<string, byte[]> bytes = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = reference,
            [slot] = source,
        };
        return BuiltInCtrlRamAuthoringAdapter.CreateCtrlRamReplaceRunContext(firmwareSource ?? CompositionHostServices.CreateBuiltInFirmwareSource(),
            BootstrapTestHost.Canonical.Projection, ic, number, paths, null, bytes);
    }

    private static byte[] Reference(string caseId)
    {
        JsonElement fixture = caseId == "nt51927-3chip-self-20260705"
            ? CanonicalGoldenTestData.LoadDirectEvidenceCase("ctrlram-replace", caseId)
            : CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId);
        JsonElement artifact = fixture.GetProperty("artifacts").EnumerateArray().Single(static artifact =>
            artifact.GetProperty("artifactId").GetString() is CompositionAddressSpaceIds.ReferenceBase or "tp-firmware-input");
        return File.ReadAllBytes(CanonicalGoldenTestData.ArtifactPath(artifact));
    }
}
