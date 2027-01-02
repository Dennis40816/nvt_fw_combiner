// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.FlashMaps;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Canonical base FWConfig count admission through the public CtrlRAM Replace entry point.</summary>
public sealed class Nt51925CtrlRamCountTests
{
    /// <summary>FW2 admits the exact base count before selecting the runtime profile, with Candidate retained.</summary>
    [Theory]
    [InlineData(1, "single", "single", 0x30000)]
    [InlineData(2, "cascade", "cascade", 0x30000)]
    [InlineData(3, "cascade", "cascade", 0x30000)]
    [InlineData(1, "1", "single", 0x40000)]
    [InlineData(2, "2", "cascade", 0x40000)]
    [InlineData(3, "3", "cascade", 0x40000)]
    public void Fw2UsesExactBaseCount(byte count, string request, string topologyLabel, int capacity)
    {
        byte[] reference = CreateReference(2, count, capacity);

        CtrlRamAuthoringSessionPreparation prepared = Prepare("NT51925", request, reference);

        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        ResolvedCapability capability = Assert.IsType<ResolvedCapability>(accepted.ExactCapability);
        V2CompiledCompositionDetails details = capability.CompiledComposition.V2Details;
        // The Domain map-input contract accepts only Requested; SourceId names the base FWConfig origin.
        Assert.Equal(new TopologySelection(count, topologyLabel, TopologySelectionSource.Requested, "base-fwconfig.chip-number"),
            details.Provenance.ResolvedMap.TopologySelection);
        Assert.Equal($"nt51925-ctrlram-replace-fw200-runtime-{topologyLabel}", details.ProfileId);
        Assert.Equal(details.IcNumberInputMode, capability.CtrlRamExecutionPlan!.IcNumberSelection.Mode);
        Assert.Equal(topologyLabel, Assert.Single(capability.CtrlRamExecutionPlan.IcNumberSelection.Parts));
        Assert.Equal(CapabilityPublicationStatus.Candidate, capability.Publication.Value);
        Assert.Equal(CompiledProfilePromotionStage.ExecutableCandidate, details.Provenance.Promotion.Stage);
    }

    /// <summary>Contradicting tokens and numeric requests are constraints, never count authority.</summary>
    [Theory]
    [InlineData(1, "cascade")]
    [InlineData(2, "single")]
    [InlineData(1, "2")]
    [InlineData(2, "1")]
    [InlineData(2, "3")]
    [InlineData(3, "2")]
    public void Fw2RejectsContradictingRequest(byte count, string request)
    {
        byte[] reference = CreateReference(2, count, 0x30000);

        CtrlRamAuthoringSessionPreparation prepared = Prepare("NT51925", request, reference);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.AcceptedSession);
        CompositionIssue mismatch = Assert.Single(prepared.Issues, static issue =>
            issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamIcNumberMismatch);
        Assert.Equal("number", mismatch.OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, mismatch.Severity);
        Assert.DoesNotContain(prepared.Issues, static issue =>
            issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamIcNumberUnsupported);
    }

    /// <summary>A count mismatch must not produce source errors for the selected replacement BIN.</summary>
    [Fact]
    public void Fw2CountMismatchReportsOnlyTheNumberIssue()
    {
        byte[] reference = CreateReference(2, 2, 0x40000);

        CtrlRamAuthoringSessionPreparation prepared = Prepare("NT51925", "3", reference);

        Assert.Null(prepared.AcceptedSession);
        CompositionIssue issue = Assert.Single(prepared.Issues);
        Assert.Equal(CompositionPlanningIssueCodes.ReplaceCtrlRamIcNumberMismatch, issue.Code);
        Assert.Equal("number", issue.OperationId);
    }

    /// <summary>Zero cannot bind the requested single count or a cascade selector minimum.</summary>
    [Theory]
    [InlineData("single")]
    [InlineData("cascade")]
    [InlineData("2")]
    public void Fw2ZeroCountBlocksBeforeSelectorBinding(string request)
    {
        byte[] reference = CreateReference(2, 0, 0x30000);

        CtrlRamAuthoringSessionPreparation prepared = Prepare("NT51925", request, reference);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.AcceptedSession);
        CompositionIssue required = Assert.Single(prepared.Issues, static issue =>
            issue.Code == InputArtifactInspectionIssueCodes.TpChipCountRequired);
        Assert.Equal(CompositionSlotIds.ReplaceBase, required.OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, required.Severity);
        Assert.DoesNotContain(prepared.Issues, static issue =>
            issue.Code == FirmwareConfigChipCountDiagnostics.ZeroWarningIssueCode);
    }

    /// <summary>A readable Common FW version does not make an invalid version/bar a valid count source.</summary>
    [Fact]
    public void Fw2InvalidFirmwareConfigBlocksCountAdmission()
    {
        byte[] reference = CreateReference(2, 2, 0x30000);
        reference[0x2F000 + FirmwareConfigLayout.FirmwareVersionBarOffset] = 0;

        CtrlRamAuthoringSessionPreparation prepared = Prepare("NT51925", "cascade", reference);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.AcceptedSession);
        Assert.Contains(prepared.Issues, static issue =>
            issue.Code == InputArtifactInspectionIssueCodes.TpChipCountUnreadable &&
            issue.Severity == CompositionIssueSeverity.Error);
    }

    /// <summary>Without the declared canonical marker, category admission blocks before any count fallback.</summary>
    [Fact]
    public void MissingCanonicalBackupBlocksBeforePostbuildSelection()
    {
        byte[] reference = CreateReference(2, 2, 0x30000);
        reference.AsSpan(0x2FFFC, 4).Clear();

        CtrlRamAuthoringSessionPreparation prepared = Prepare("NT51925", "cascade", reference);

        Assert.False(prepared.Succeeded);
        Assert.Null(prepared.AcceptedSession);
        Assert.Contains(prepared.Issues, static issue =>
            issue.Code == CompositionPlanningIssueCodes.ReplaceCtrlRamPostbuildCategoryUnknown &&
            issue.Severity == CompositionIssueSeverity.Error);
    }

    /// <summary>FW1 keeps its request-selected cascade and warning-only zero count.</summary>
    [Fact]
    public void Fw1KeepsRequestedCascadeMinimum()
    {
        byte[] reference = CreateReference(1, 0, 0x30000);

        CtrlRamAuthoringSessionPreparation prepared = Prepare("NT51925", "cascade", reference);

        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        CompiledComposition composition = accepted.ExactCapability!.CompiledComposition;
        Assert.Equal("nt51925-ctrlram-replace-fw141-runtime-cascade", composition.V2Details.ProfileId);
        Assert.Equal(new TopologySelection(2, "cascade", TopologySelectionSource.Requested, "ic-number"),
            composition.V2Details.Provenance.ResolvedMap.TopologySelection);
    }

    /// <summary>NT51926 FW2 keeps its request-selected cascade and warning-only zero count.</summary>
    [Fact]
    public void OtherIcKeepsRequestedCascadeMinimum()
    {
        byte[] reference = new byte[0x40000];
        reference[0x24] = 0xC0;
        reference[0x3B000 + FirmwareConfigLayout.FirmwareVersionOffset] = 0x42;
        reference[0x3B000 + FirmwareConfigLayout.FirmwareVersionBarOffset] = 0xBD;
        reference[0x3B000 + FirmwareConfigLayout.CommonFwMajorVersionOffset] = 2;
        byte[] marker = [0, 0x4E, 0x56, 0x54];
        marker.CopyTo(reference, 0x3BFFC);

        CtrlRamAuthoringSessionPreparation prepared = Prepare("NT51926", "cascade", reference);

        Assert.True(prepared.Succeeded, CompositionExecutionTestSupport.FormatIssues(prepared.Issues));
        ActiveSessionSnapshot accepted = Assert.IsType<ActiveSessionSnapshot>(prepared.AcceptedSession);
        CompiledComposition composition = accepted.ExactCapability!.CompiledComposition;
        Assert.Equal("nt51926-ctrlram-replace-fw200-runtime-cascade", composition.V2Details.ProfileId);
        Assert.Equal(new TopologySelection(2, "cascade", TopologySelectionSource.Requested, "ic-number"),
            composition.V2Details.Provenance.ResolvedMap.TopologySelection);
    }

    /// <summary>The declared source refuses missing metadata even when a request could bind a plan.</summary>
    [Fact]
    public void Fw2ProfileAdmissionRejectsMissingMetadata()
    {
        Assert.True(LegacyCombinerPostbuildCatalog.TrySelectProfileForCommonFwVersion(
            "NT51925", "2.0.0", out LegacyCombinerPostbuildProfile? profile, out string? error), error);

        bool admitted = profile!.TryResolvePlan(
            IcNumberSelection.FromToken("cascade"), null,
            out LegacyCombinerPostbuildCommandPlan? plan, out CompositionIssue? issue);

        Assert.False(admitted);
        Assert.Null(plan);
        Assert.Equal(InputArtifactInspectionIssueCodes.TpChipCountUnreadable, issue!.Code);
    }

    internal static byte[] CreateReference(byte major, byte count, int capacity)
    {
        byte[] reference = Nt51925MapClassificationTests.CreateReference(major, capacity, fullFlash: capacity == 0x40000);
        reference[0x2F000 + FirmwareConfigLayout.ChipNumberOffset] = count;
        return reference;
    }

    private static CtrlRamAuthoringSessionPreparation Prepare(string icId, string request, byte[] reference)
    {
        (Dictionary<string, string> paths, Dictionary<string, byte[]> inputs) = Inputs(reference);
        AuthoringSessionState session = new(ExperienceIds.CtrlRamReplace);
        return BootstrapTestHost.Canonical.CtrlRamAuthoring.PrepareSession(
            session, icId, request, paths, inputs);
    }

    internal static (Dictionary<string, string> Paths, Dictionary<string, byte[]> Bytes) Inputs(byte[] reference)
    {
        byte[] replacement = new byte[0x120];
        replacement[0] = 0x5A;
        Dictionary<string, string> paths = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = Path.GetFullPath("synthetic-single-cascade-99-base.bin"),
            ["replace-ctrlram-vn"] = Path.GetFullPath("synthetic-vn.bin"),
        };
        Dictionary<string, byte[]> inputs = new(StringComparer.Ordinal)
        {
            [CompositionSlotIds.ReplaceBase] = reference,
            ["replace-ctrlram-vn"] = replacement,
        };
        return (paths, inputs);
    }
}
