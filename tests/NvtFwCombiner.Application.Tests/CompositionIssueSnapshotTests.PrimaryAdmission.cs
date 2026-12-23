// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware.Integrity;

namespace NvtFwCombiner.Application.Tests;

// The primary finding is the one whose occurrence carries the inspection. These tests pin which finding that is
// and what it decides for Build, the slot's issue code and its next action.
public sealed partial class CompositionIssueSnapshotTests
{
    /// <summary>A valid source allows Build and has no primary finding, even when it reports an information finding.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ValidSourceAllowsBuildWithoutAPrimaryFinding(bool withInformationFinding)
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge,
            validationRequirement: withInformationFinding
                ? FindingRule("range-rule", CompiledValidationSeverity.Info, "input.range", new ByteRange(0, 2))
                : null);

        AuthoringInputSlotStatus slot = InspectSlot(capability, [0xAA, 0xAA, 0x30, 0x40]);

        AssertAdmission(slot, CompiledInputArtifactInspectionSeverity.Valid, InputArtifactInspectionIssueCodes.Ready,
            CompiledInputArtifactInspectionNextAction.None, withInformationFinding ? ["input.range"] : []);
    }

    /// <summary>A short source is refused by its length finding.</summary>
    [Fact]
    public void ShortSourceIsRefusedByItsLengthFinding()
    {
        AuthoringInputSlotStatus slot = InspectSlot(CreateCapability(ExperienceIds.StandardMerge), [0x10, 0x20, 0x30]);

        AssertAdmission(slot, CompiledInputArtifactInspectionSeverity.Blocking, CompositionIssueCodes.InputSourceViewIncomplete,
            CompiledInputArtifactInspectionNextAction.SelectCompatibleInput, [CompositionIssueCodes.InputSourceViewIncomplete]);
    }

    /// <summary>An unexpected outer length on its own warns without blocking Build.</summary>
    [Fact]
    public void UnexpectedOuterLengthAloneWarnsWithoutBlockingBuild()
    {
        AuthoringInputSlotStatus slot = InspectSlot(
            WithFindingEnvelope(CreateCapability(ExperienceIds.StandardMerge)), [0x10, 0x20, 0x30, 0x40]);

        AssertAdmission(slot, CompiledInputArtifactInspectionSeverity.Warning, "input.envelope",
            CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength, ["input.envelope"]);
    }

    /// <summary>Trailing bytes after a declared prefix are what the operator is asked to review.</summary>
    [Fact]
    public void TrailingBytesAfterADeclaredPrefixAreTheReviewedFinding()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge,
            inputLengthRequirement: DeclaredPrefixRequirement());

        AuthoringInputSlotStatus slot = InspectSlot(capability, [0x10, 0x20, 0x30, 0x40, 0x50]);

        AssertAdmission(slot, CompiledInputArtifactInspectionSeverity.Warning, "TEST_OUTER_LENGTH",
            CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes, ["TEST_OUTER_LENGTH"]);
    }

    /// <summary>A load warning on an otherwise valid source is published once, as the primary finding.</summary>
    [Fact]
    public void LoadWarningIsThePrimaryFindingOfAnOtherwiseValidSource()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge,
            validationRequirement: FindingRule("range-rule", CompiledValidationSeverity.Warning, "input.range", new ByteRange(0, 2)));

        AuthoringInputSlotStatus slot = InspectSlot(capability, [0xAA, 0xAA, 0x30, 0x40]);

        AssertAdmission(slot, CompiledInputArtifactInspectionSeverity.Warning, "input.range",
            CompiledInputArtifactInspectionNextAction.None, ["input.range"]);
    }

    /// <summary>A load warning does not replace an earlier warning as the primary finding.</summary>
    [Fact]
    public void LoadWarningKeepsTheEarlierWarningAsPrimary()
    {
        ResolvedCapability capability = WithFindingEnvelope(CreateCapability(ExperienceIds.StandardMerge,
            validationRequirement: FindingRule("range-rule", CompiledValidationSeverity.Warning, "input.range", new ByteRange(0, 2))));

        AuthoringInputSlotStatus slot = InspectSlot(capability, [0xAA, 0xAA, 0x30, 0x40]);

        AssertAdmission(slot, CompiledInputArtifactInspectionSeverity.Warning, "input.envelope",
            CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength, ["input.envelope", "input.range"]);
    }

    /// <summary>A load error takes over from an earlier warning and blocks Build.</summary>
    [Fact]
    public void LoadErrorTakesOverFromAnEarlierWarningAndBlocksBuild()
    {
        ResolvedCapability capability = WithFindingEnvelope(CreateCapability(ExperienceIds.StandardMerge,
            validationRequirement: FindingRule("range-rule", CompiledValidationSeverity.Error, "input.range", new ByteRange(0, 2))));

        AuthoringInputSlotStatus slot = InspectSlot(capability, [0xAA, 0xAA, 0x30, 0x40]);

        AssertAdmission(slot, CompiledInputArtifactInspectionSeverity.Blocking, "input.range",
            CompiledInputArtifactInspectionNextAction.None, ["input.envelope", "input.range"]);
    }

    /// <summary>A TP IC Count refusal takes over from an outer-length warning and blocks Build.</summary>
    [Fact]
    public void TpChipCountRefusalTakesOverFromAnOuterLengthWarningAndBlocksBuild()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge,
            inputLengthRequirement: DeclaredPrefixRequirement(), artifactClass: CompiledInputArtifactClass.TpFirmware);

        AuthoringInputSlotStatus slot = InspectSlot(capability, [0x10, 0x20, 0x30, 0x40, 0x50]);

        AssertAdmission(slot, CompiledInputArtifactInspectionSeverity.Blocking, InputArtifactInspectionIssueCodes.TpChipCountUnreadable,
            CompiledInputArtifactInspectionNextAction.SelectCompatibleInput,
            ["TEST_OUTER_LENGTH", InputArtifactInspectionIssueCodes.TpChipCountUnreadable]);
    }

    /// <summary>
    /// A vendor-footer refusal blocks Build, but its finding does not carry the inspection: the refusal names the
    /// address space as its operation and the footer issue names none.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void VendorFooterRefusalBlocksBuildWithoutPublishingItsInspection(bool withLoadWarning)
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge,
            validationRequirement: withLoadWarning
                ? FindingRule("range-rule", CompiledValidationSeverity.Warning, "input.range", new ByteRange(0, 2))
                : null);

        AuthoringInputSlotStatus slot = InspectWithRefusedFooter(capability, [0xAA, 0xAA, 0x30, 0x40]);

        string code = VendorFooterReader.ValueMismatchIssueCode;
        AssertAdmission(slot, CompiledInputArtifactInspectionSeverity.Blocking, code,
            CompiledInputArtifactInspectionNextAction.SelectCompatibleInput,
            withLoadWarning ? ["input.range", code] : [code], publishesInspection: false);
        Assert.Equal(SourceSpace, slot.Inspection!.IssueOperationId);
        Assert.Equal(new ByteRange(4, VendorFooterReader.Length), slot.Inspection.IgnoredTrailingRange);
        CompositionIssueOccurrence refusal = Assert.Single(ProjectSlot(slot).Occurrences,
            occurrence => occurrence.OccurrenceId.Cause.Code == code);
        Assert.Equal(new CompositionIssueLocation(SourceSpace, SourceSlot,
            sourceRange: withLoadWarning ? new ByteRange(0, 2) : null), Assert.Single(refusal.Locations));
    }

    /// <summary>A short payload keeps its length finding as the primary when the footer also fails.</summary>
    [Fact]
    public void ShortPayloadKeepsItsLengthFindingWhenTheFooterAlsoFails()
    {
        AuthoringInputSlotStatus slot = InspectWithRefusedFooter(CreateCapability(ExperienceIds.StandardMerge), [0x10, 0x20, 0x30]);

        AssertAdmission(slot, CompiledInputArtifactInspectionSeverity.Blocking, CompositionIssueCodes.InputSourceViewIncomplete,
            CompiledInputArtifactInspectionNextAction.SelectCompatibleInput, [CompositionIssueCodes.InputSourceViewIncomplete]);
        Assert.Equal<CompositionIssueLocation>(
            [new(SourceSpace, SourceSlot, sourceRange: new ByteRange(0, 4)),
                new(SourceSpace, SourceSlot, sourceRange: new ByteRange(3, VendorFooterReader.Length))],
            Assert.Single(ProjectSlot(slot).Occurrences).Locations);
    }

    private static CompiledSourceViewCoverageInputLengthRequirement DeclaredPrefixRequirement()
    {
        return new CompiledSourceViewCoverageInputLengthRequirement([4], "TEST_OUTER_LENGTH", 4, "TEST_SHORT_INPUT");
    }

    private static AuthoringInputSlotStatus InspectSlot(ResolvedCapability capability, byte[] bytes)
    {
        return AuthoringInputSlotInspectionService.Inspect(capability, new AuthoringRevision(7),
            new InputSelectionMemberReadiness(SourceSlot, true, ResolvedChildReadiness.Ready, true, null, null), SourceSpace, bytes);
    }

    private static AuthoringInputSlotStatus InspectWithRefusedFooter(ResolvedCapability capability, byte[] payload)
    {
        byte[] source = [.. payload, .. new byte[VendorFooterReader.Length]];
        CompositionIssue issue = new(VendorFooterReader.ValueMismatchIssueCode, "Synthetic footer refusal.");
        return AuthoringInputSlotInspectionService.InspectBatch(capability, new AuthoringRevision(7),
            new Dictionary<string, ReadOnlyMemory<byte>?> { [SourceSpace] = source }, null, null, null,
            _ => new InputVendorFooter(FileStamp.FromBytes(source), payload.Length, null, null, issue))[SourceSpace];
    }

    private static CompositionIssueSnapshot ProjectSlot(AuthoringInputSlotStatus slot)
    {
        CompositionIssueSnapshotIdentity identity = new(slot.WorkflowId, slot.RouteId, slot.AuthoringRevision,
            slot.ResolutionToken, CompositionIssueStage.Authoring);
        return CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [slot]);
    }

    private static void AssertAdmission(AuthoringInputSlotStatus slot, CompiledInputArtifactInspectionSeverity severity,
        string issueCode, CompiledInputArtifactInspectionNextAction nextAction, string[] findingCodes,
        bool publishesInspection = true)
    {
        CompiledInputArtifactInspectionResult inspection = Assert.IsType<CompiledInputArtifactInspectionResult>(slot.Inspection);
        bool blocksBuild = severity == CompiledInputArtifactInspectionSeverity.Blocking;
        Assert.Equal(severity, inspection.Severity);
        Assert.Equal(issueCode, inspection.IssueCode);
        Assert.Equal(blocksBuild, inspection.BlocksBuild);
        Assert.Equal(nextAction, inspection.NextAction);
        Assert.Equal(blocksBuild, slot.BlocksBuild);
        Assert.Equal(blocksBuild, slot.AcceptedBytes is null);
        Assert.Equal(issueCode, slot.InspectionIssueCode);
        Assert.Equal(nextAction, slot.InspectionNextAction);
        Assert.Equal(findingCodes, slot.InspectionFindings.Select(static finding => finding.Identity.IssueCode));
        CompositionIssueOccurrence[] carriers = [.. ProjectSlot(slot).Occurrences.Where(static occurrence =>
            occurrence.Details.OfType<CompositionIssueInputDetail>().Any(static detail => detail.Inspection is not null))];
        if (severity == CompiledInputArtifactInspectionSeverity.Valid || !publishesInspection)
        {
            Assert.Empty(carriers);
            return;
        }

        CompositionIssueOccurrence primary = Assert.Single(carriers);
        Assert.Equal(issueCode, primary.OccurrenceId.Cause.Code);
        Assert.Equal(blocksBuild ? CompositionIssueSeverity.Error : CompositionIssueSeverity.Warning, primary.Severity);
        CompositionIssueInputDetail detail = Assert.IsType<CompositionIssueInputDetail>(Assert.Single(primary.Details));
        Assert.Equal(nextAction, detail.NextAction);
        Assert.Equal(issueCode, detail.Inspection!.IssueCode);
    }
}
