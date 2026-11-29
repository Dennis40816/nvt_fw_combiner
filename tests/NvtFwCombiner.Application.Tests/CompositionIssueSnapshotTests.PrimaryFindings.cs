// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Security.Cryptography;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionIssueSnapshotTests
{
    /// <summary>An accepted source publishes an unreadable range only when it is the primary result.</summary>
    [Theory]
    [InlineData(CompiledValidationSeverity.Warning)]
    [InlineData(CompiledValidationSeverity.Error)]
    public void AcceptedSourcePublishesItsOutOfBoundsPrimaryFinding(CompiledValidationSeverity severity)
    {
        byte[] bytes = [0x10, 0x20, 0x30, 0x40];
        ByteRange outside = new(4, 2);
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge,
            validationRequirement: FindingRule("range-rule", severity, "input.range", outside));
        InputDiagnosticEvidence evidence = new(SourceSpace, 4, 6, outside, null);
        string findingSeverity = CompositionIssueSeverity.FromCompiled(severity);
        CompositionIssue issue = OutsideRangeIssue(severity, outside);
        CompiledInputArtifactInspectionFinding finding = new(new(SourceSlot, SourceSpace, issue.Code, outside, "range-rule"),
            findingSeverity, CompiledInputArtifactInspectionNextAction.None, evidence,
            severity == CompiledValidationSeverity.Error ? issue : null);
        CompiledInputArtifactInspectionResult expected = ExpectedAcceptedRangeInspection(bytes, severity, issue, evidence, [finding]);

        (CompiledInputArtifactInspectionResult inspection, AuthoringInputSlotStatus slot,
            CompositionIssueSnapshotIdentity identity) = InspectPrimaryFinding(capability, bytes);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [slot]);

        AssertPrimaryFinding(expected, inspection, slot);
        CompositionIssueLocation location = new(SourceSpace, SourceSlot, operationId: "range-rule", sourceRange: outside);
        AssertCompleteFindingSnapshot(identity,
            [ExpectedFinding(identity, new(CompositionIssueSource.Input, issue.Code, SourceSlot, Location: location),
                findingSeverity, expected, CompiledInputArtifactInspectionNextAction.None, location)], snapshot);
    }

    /// <summary>Both declaration orders retain the canonical evaluable primary and omit the unreadable secondary.</summary>
    [Theory]
    [InlineData(CompiledValidationSeverity.Warning, true)]
    [InlineData(CompiledValidationSeverity.Warning, false)]
    [InlineData(CompiledValidationSeverity.Error, true)]
    [InlineData(CompiledValidationSeverity.Error, false)]
    public void MixedRangeDeclarationOrdersPublishExactlyOnePrimaryFinding(
        CompiledValidationSeverity severity, bool outsideDeclaredFirst)
    {
        byte[] bytes = [0xAA, 0xAA, 0x30, 0x40];
        ByteRange repeated = new(0, 2);
        ByteRange outside = new(4, 2);
        ByteRange[] declared = outsideDeclaredFirst ? [outside, repeated] : [repeated, outside];
        CompiledUniformInputRangeValidation rule = FindingRule("range-rule", severity, "input.range", declared);
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge, validationRequirement: rule);
        string findingSeverity = CompositionIssueSeverity.FromCompiled(severity);
        InputDiagnosticEvidence evidence = new(SourceSpace, null, null, repeated, 0xAA);
        CompositionIssue issue = new("input.range",
            $"Input range {repeated} in '{SourceSpace}' is a repeated-byte placeholder and cannot be used.",
            "range-rule", findingSeverity);
        CompiledInputArtifactInspectionFinding finding = new(new(SourceSlot, SourceSpace, issue.Code, repeated, "range-rule"),
            findingSeverity, CompiledInputArtifactInspectionNextAction.None, evidence, issue);
        CompiledInputArtifactInspectionResult expected = ExpectedAcceptedRangeInspection(bytes, severity, issue, evidence, [finding]);

        (CompiledInputArtifactInspectionResult inspection, AuthoringInputSlotStatus slot,
            CompositionIssueSnapshotIdentity identity) = InspectPrimaryFinding(capability, bytes);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [slot]);

        Assert.Equal<ByteRange>([repeated, outside], rule.Ranges);
        AssertPrimaryFinding(expected, inspection, slot);
        CompositionIssueLocation location = new(SourceSpace, SourceSlot, operationId: "range-rule", sourceRange: repeated);
        AssertCompleteFindingSnapshot(identity,
            [ExpectedFinding(identity, new(CompositionIssueSource.Input, issue.Code, SourceSlot, Location: location),
                findingSeverity, expected, CompiledInputArtifactInspectionNextAction.None, location)], snapshot);
        Assert.DoesNotContain(inspection.Findings, item => item.Identity.SourceRange == outside);
    }

    /// <summary>An envelope remains the primary Warning; a replacement Error retains that evaluated Warning.</summary>
    [Theory]
    [InlineData(CompiledValidationSeverity.Warning)]
    [InlineData(CompiledValidationSeverity.Error)]
    public void EnvelopeWarningRetainsItsSeverityWhenOutOfBoundsValidationRuns(CompiledValidationSeverity severity)
    {
        byte[] bytes = [0x10, 0x20, 0x30, 0x40];
        ByteRange outside = new(4, 2);
        ResolvedCapability capability = WithFindingEnvelope(CreateCapability(ExperienceIds.StandardMerge,
            validationRequirement: FindingRule("range-rule", severity, "input.range", outside)));
        CompiledInputArtifactInspectionFinding envelope = new(new(SourceSlot, SourceSpace, "input.envelope", null, SourceSpace),
            CompositionIssueSeverity.Warning, CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength, null);
        CompositionIssue issue = OutsideRangeIssue(severity, outside);
        InputDiagnosticEvidence evidence = new(SourceSpace, 4, 6, outside, null);
        CompiledInputArtifactInspectionFinding error = new(new(SourceSlot, SourceSpace, issue.Code, outside, "range-rule"),
            CompositionIssueSeverity.Error, CompiledInputArtifactInspectionNextAction.None, evidence, issue);
        CompiledInputArtifactInspectionResult expected = severity == CompiledValidationSeverity.Warning
            ? new(SourceSpace, SourceSlot, 4, InputHash(bytes), 4, [8], new ByteRange(0, 4), InputHash(bytes), null,
                CompiledInputArtifactInspectionSeverity.Warning, "input.envelope", false,
                CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength)
            {
                IssueOperationId = SourceSpace,
                Findings = [envelope],
            }
            : ExpectedAcceptedRangeInspection(bytes, severity, issue, evidence, [envelope, error]) with { ExpectedOuterLengths = [8] };

        (CompiledInputArtifactInspectionResult inspection, AuthoringInputSlotStatus slot,
            CompositionIssueSnapshotIdentity identity) = InspectPrimaryFinding(capability, bytes);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [slot]);

        AssertPrimaryFinding(expected, inspection, slot);
        CompositionIssueLocation envelopeLocation = new(SourceSpace, SourceSlot,
            operationId: severity == CompiledValidationSeverity.Warning ? SourceSpace : null);
        CompositionIssueLocation errorLocation = new(SourceSpace, SourceSlot, operationId: "range-rule", sourceRange: outside);
        CompositionIssueCauseRef envelopeCause = new(CompositionIssueSource.Input, "input.envelope", SourceSlot,
            severity == CompiledValidationSeverity.Error ? SourceSpace : string.Empty,
            severity == CompiledValidationSeverity.Error ? null : envelopeLocation);
        CompositionIssueOccurrence warning = ExpectedFinding(identity, envelopeCause, CompositionIssueSeverity.Warning,
            severity == CompiledValidationSeverity.Warning ? expected : null,
            CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength, envelopeLocation);
        CompositionIssueOccurrence[] occurrences = severity == CompiledValidationSeverity.Warning
            ? [warning]
            : [warning, ExpectedFinding(identity, new(CompositionIssueSource.Input, issue.Code, SourceSlot, Location: errorLocation),
                CompositionIssueSeverity.Error, expected, CompiledInputArtifactInspectionNextAction.None, errorLocation)];
        AssertCompleteFindingSnapshot(identity, occurrences, snapshot);
        Assert.Equal(CompositionIssueSeverity.Warning,
            Assert.Single(snapshot.Occurrences, item => item.OccurrenceId.Cause.Code == "input.envelope").Severity);
        Assert.Equal(severity == CompiledValidationSeverity.Error,
            snapshot.Occurrences.Any(static item => item.Severity == CompositionIssueSeverity.Error));
    }

    /// <summary>Evidence-free trailing ranges use the reference projection only in the bank reference space.</summary>
    [Theory]
    [InlineData("reference", 10)]
    [InlineData("replacement", 4)]
    public void BankTrailingFindingWithoutEvidenceUsesItsAddressSpaceGuard(string addressSpaceId, long expectedStart)
    {
        CompiledReferenceBank bank = SyntheticReferenceBank();
        CompiledInputArtifactInspectionResult local = new(addressSpaceId, "local-slot", 6, Hash, 4, [4], new ByteRange(0, 4), Hash,
            new ByteRange(4, 2), CompiledInputArtifactInspectionSeverity.Warning, "input.tail", false,
            CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes)
        {
            IssueOperationId = addressSpaceId,
        };
        local = local with { Findings = [CompiledInputArtifactInspectionFinding.FromSummary(local)] };
        CompiledInputArtifactInspectionResult outer = new("outer-reference", "base", 12, Hash, 12, [12], new ByteRange(0, 12), Hash,
            null, CompiledInputArtifactInspectionSeverity.Valid, InputArtifactInspectionIssueCodes.Ready, false,
            CompiledInputArtifactInspectionNextAction.None);
        CompiledInputArtifactInspectionFinding expectedFinding = new(
            new("base", addressSpaceId, "input.tail", new ByteRange(expectedStart, 2), $"b-bank/{addressSpaceId}"),
            CompositionIssueSeverity.Warning, CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes, null);
        CompiledInputArtifactInspectionResult expected = outer with
        {
            Severity = CompiledInputArtifactInspectionSeverity.Warning,
            IssueCode = "input.tail",
            IssueOperationId = $"b-bank/{addressSpaceId}",
            NextAction = CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes,
            Findings = [expectedFinding],
        };

        CompiledInputArtifactInspectionResult projected = CompiledReferenceBankInspection.ProjectFinding(bank, local, outer, 12);
        AuthoringInputSlotStatus slot = new(Route, Token, Identity.Revision, Hash, Hash,
            new InputSelectionMemberReadiness("base", true, ResolvedChildReadiness.Ready, true, null, null),
            outer.AddressSpaceId, AuthoringSlotLifecycle.Warning, null, projected);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [slot]);

        Assert.Null(local.DiagnosticEvidence);
        CompiledInputArtifactInspectionFinding localFinding = Assert.Single(local.Findings);
        Assert.Null(localFinding.DiagnosticEvidence);
        Assert.Equal(new ByteRange(4, 2), localFinding.Identity.SourceRange);
        Assert.Equivalent(expected, projected, strict: true);
        _ = Assert.Single(projected.Findings, finding => finding.MatchesSummary(projected));
        CompositionIssueLocation location = new(addressSpaceId, "base", operationId: $"b-bank/{addressSpaceId}",
            sourceRange: new ByteRange(expectedStart, 2));
        AssertCompleteFindingSnapshot(Identity,
            [ExpectedFinding(Identity, new(CompositionIssueSource.Input, "input.tail", "base", Location: location),
                CompositionIssueSeverity.Warning, expected, CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes,
                location)], snapshot);
    }

    /// <summary>A real local CtrlRAM inspection can publish a trailing range without diagnostic evidence.</summary>
    [Fact]
    public void LocalCtrlRamInspectionPublishesTrailingRangeWithoutEvidence()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.CtrlRamReplace);
        byte[] bytes = [0x10, 0x20, 0x30, 0x40, 0x50, 0x60];
        CompiledInputArtifactInspectionFinding expected = new(
            new(SourceSlot, SourceSpace, "APPLICATION_TEST_CTRLRAM_TRUNCATED", new ByteRange(4, 2), SourceSpace),
            CompositionIssueSeverity.Warning, CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes, null);

        CompiledInputArtifactInspectionResult local = CompiledInputArtifactInspectionService.Inspect(
            capability.CompiledComposition, SourceSpace, bytes);

        Assert.Equivalent(expected, Assert.Single(local.Findings), strict: true);
        Assert.Null(local.DiagnosticEvidence);
    }

    private static CompositionIssue OutsideRangeIssue(CompiledValidationSeverity severity, ByteRange range)
    {
        return new CompositionIssue("input.range", $"Input validation range {range} is outside address space '{SourceSpace}'.",
            "range-rule", CompositionIssueSeverity.FromCompiled(severity));
    }

    private static string InputHash(byte[] bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }

    private static CompiledInputArtifactInspectionResult ExpectedAcceptedRangeInspection(byte[] bytes,
        CompiledValidationSeverity severity, CompositionIssue issue, InputDiagnosticEvidence evidence,
        CompiledInputArtifactInspectionFinding[] findings)
    {
        bool blocksBuild = severity == CompiledValidationSeverity.Error;
        return new CompiledInputArtifactInspectionResult(SourceSpace, SourceSlot, 4, InputHash(bytes), 4, [],
            new ByteRange(0, 4), InputHash(bytes), null,
            blocksBuild ? CompiledInputArtifactInspectionSeverity.Blocking : CompiledInputArtifactInspectionSeverity.Warning,
            issue.Code, blocksBuild, CompiledInputArtifactInspectionNextAction.None)
        {
            DiagnosticEvidence = evidence,
            AdmissionIssue = blocksBuild ? issue : null,
            IssueOperationId = "range-rule",
            Findings = findings,
        };
    }

    private static (CompiledInputArtifactInspectionResult Inspection, AuthoringInputSlotStatus Slot,
        CompositionIssueSnapshotIdentity Identity) InspectPrimaryFinding(ResolvedCapability capability, byte[] bytes)
    {
        CompiledInputArtifactInspectionResult inspection = CompiledInputArtifactInspectionService.Inspect(
            capability.CompiledComposition, SourceSpace, bytes);
        AuthoringInputSlotStatus slot = AuthoringInputSlotInspectionService.Inspect(capability, new AuthoringRevision(7),
            new InputSelectionMemberReadiness(SourceSlot, true, ResolvedChildReadiness.Ready, true, null, null), SourceSpace, bytes);
        return (inspection, slot, new CompositionIssueSnapshotIdentity(slot.WorkflowId, slot.RouteId, slot.AuthoringRevision,
            slot.ResolutionToken, CompositionIssueStage.Authoring));
    }

    private static void AssertPrimaryFinding(CompiledInputArtifactInspectionResult expected,
        CompiledInputArtifactInspectionResult inspection, AuthoringInputSlotStatus slot)
    {
        Assert.Equivalent(expected, inspection, strict: true);
        Assert.Equivalent(expected, slot.Inspection, strict: true);
        Assert.Equivalent(expected.Findings, slot.InspectionFindings, strict: true);
        Assert.Equal(expected.Findings.Select(static finding => finding.Identity), inspection.Findings.Select(static finding => finding.Identity));
        Assert.Equal(expected.Findings.Select(static finding => finding.Identity), slot.InspectionFindings.Select(static finding => finding.Identity));
        CompiledInputArtifactInspectionFinding primary = Assert.Single(inspection.Findings, finding => finding.MatchesSummary(inspection));
        Assert.Equal(inspection.BlocksBuild ? CompositionIssueSeverity.Error : CompositionIssueSeverity.Warning, primary.Severity);
        _ = Assert.Single(slot.InspectionFindings, finding => finding.MatchesSummary(slot.Inspection!));
    }

    private static ResolvedCapability WithFindingEnvelope(ResolvedCapability original)
    {
        V2CompiledCompositionDetails details = original.CompiledComposition.V2Details;
        V2CompilationProvenance provenance = details.Provenance;
        ResolvedMapV2CompilationContext context = Assert.IsType<ResolvedMapV2CompilationContext>(provenance.Context);
        SourceEnvelopeExtent envelope = new(SourceSlot, "root", context.ResolvedMap.ImageMap.MapId,
            context.ResolvedMap.CapacityBytes, 4, [8], "input.envelope");
        V2CompilationProvenance replacement = new(provenance.Bundle, provenance.ProfileEntry,
            new ResolvedMapV2CompilationContext(context.ResolvedMap, envelope), provenance.Promotion,
            provenance.ProfileEvidenceRefs, provenance.ValidationRequirements, provenance.RequiredCapabilities);
        V2CompiledCompositionDetails replacementDetails = new(details.ProfileId, details.ProfileVersion, details.ExperienceId,
            details.CompositionKind, replacement, details.InputContract, details.RegionAccessContract, details.OutputNamingRequirement,
            details.IcNumberInputMode, details.AdditionalDeliveries, details.Ab);
        CompiledComposition composition = CompiledComposition.CreateV2RuntimeExecutable(original.CompiledComposition.Plan, replacementDetails);
        return new ResolvedCapability(original.Identity, original.CapabilityFingerprint, composition, original.Authoring,
            original.Publication, original.Evidence, original.MetadataPlan, original.ResolutionToken);
    }
}
