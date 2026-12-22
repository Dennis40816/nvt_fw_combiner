// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionIssueSnapshotTests
{
    private static (AuthoringInputSlotStatus Slot, CompositionIssueSnapshotIdentity Identity) InspectFindingSlot(
        byte[]? bytes,
        IReadOnlyList<CompiledValidationRequirement> requirements,
        string workflowId = ExperienceIds.StandardMerge,
        bool observeAbVersion = false)
    {
        ResolvedCapability capability = CreateCapability(workflowId,
            validationRequirements: requirements, observeAbVersion: observeAbVersion);
        AuthoringInputSlotStatus slot = AuthoringInputSlotInspectionService.Inspect(capability, new AuthoringRevision(7),
            new InputSelectionMemberReadiness(SourceSlot, true, ResolvedChildReadiness.Ready, true, null, null),
            SourceSpace, bytes is null ? (ReadOnlyMemory<byte>?)null : new ReadOnlyMemory<byte>(bytes));
        return (slot, new CompositionIssueSnapshotIdentity(slot.WorkflowId, slot.RouteId, slot.AuthoringRevision,
            slot.ResolutionToken, CompositionIssueStage.Authoring));
    }

    private static CompiledUniformInputRangeValidation FindingRule(
        string ruleId, CompiledValidationSeverity severity, string code, params ByteRange[] ranges)
    {
        return CompiledValidationRequirements.RejectUniformInputRanges(ruleId, severity, code, SourceSpace, ranges);
    }

    private static CompiledReferenceBank SyntheticReferenceBank()
    {
        CompositionPlan plan = new(ImageInitialization.Reference("output", "reference", 6),
            [new AddressSpace("reference", 6, AddressSpaceMutability.Immutable),
                new AddressSpace("output", 6, AddressSpaceMutability.Mutable)], []);
        CompiledComposition composition = CompiledCompositionTestFactory.Create(plan,
            new TestCompiledCompositionIdentity("synthetic", "1.0.0", "NT-SYNTHETIC", ExperienceIds.CtrlRamReplace,
                ExperienceIds.CtrlRamReplace, CompositionKind.Replace), "test.bin");
        return new CompiledReferenceBank("b-bank", "bank-work", new ByteRange(6, 6),
            new FirmwareArtifactPayload("ab-replace/b/reference", new byte[6]).Identity, composition);
    }

    private static CompositionIssueOccurrence ExpectedFinding(
        CompositionIssueSnapshotIdentity identity,
        CompositionIssueCauseRef cause,
        string severity,
        CompiledInputArtifactInspectionResult? inspection,
        CompiledInputArtifactInspectionNextAction action,
        params CompositionIssueLocation[] locations)
    {
        CompositionIssueCauseRef reference = new(CompositionIssueSource.Input, cause.Code, cause.SubjectId);
        return new CompositionIssueOccurrence(new CompositionIssueOccurrenceId(identity, cause), severity,
            [new CompositionIssueReference(reference, severity, new CompositionIssueInputDetail(inspection, action), locations)],
            new CompositionIssueSlotTarget(cause.SubjectId));
    }

    private static void AssertCompleteFindingSnapshot(
        CompositionIssueSnapshotIdentity identity,
        CompositionIssueOccurrence[] occurrences,
        CompositionIssueSnapshot actual)
    {
        CompositionIssueSnapshot expected = new(identity, occurrences, []);
        Assert.Equivalent(expected, actual, strict: true);
        Assert.Equal(occurrences.Select(static occurrence => occurrence.OccurrenceId),
            actual.Occurrences.Select(static occurrence => occurrence.OccurrenceId));
        Assert.Equal(expected.Groups.SelectMany(static group => group.Members), actual.Groups.SelectMany(static group => group.Members));
    }

    /// <summary>Ambiguous same-code input owners leave the terminal refusal visible as a separate Error.</summary>
    [Fact]
    public void BuildRefusalWithErrorAndWarningOwnersRetainsItsOwnError()
    {
        (AuthoringInputSlotStatus slot, CompositionIssueSnapshotIdentity identity) = InspectFindingSlot(
            [0xAA, 0xAA, 0xBB, 0xBB],
            [FindingRule("error-rule", CompiledValidationSeverity.Error, "input.same", new ByteRange(0, 2)),
                FindingRule("warning-rule", CompiledValidationSeverity.Warning, "input.same", new ByteRange(2, 2))]);
        CompositionIssueLocation errorLocation = new(SourceSpace, SourceSlot, operationId: "error-rule", sourceRange: new ByteRange(0, 2));
        CompositionIssueLocation warningLocation = new(SourceSpace, SourceSlot, operationId: "warning-rule", sourceRange: new ByteRange(2, 2));
        CompositionIssueCauseRef inputCause = new(CompositionIssueSource.Input, "input.same", SourceSlot);
        CapabilityActionBlocker blocker = new(CapabilityActionReadinessIssueCodes.InputBlocked, CapabilityReadinessDimension.Input,
            SourceSlot, "Owner refusal.", CapabilityReadinessNextAction.CorrectInput)
        {
            Cause = inputCause,
        };
        CapabilityActionAvailability availability = Availability(blocker);
        CompositionIssueCauseRef refusalCause = new(CompositionIssueSource.Capability, blocker.Code, SourceSlot, "Input");
        CompositionIssueOccurrence refusal = new(new CompositionIssueOccurrenceId(identity, refusalCause), CompositionIssueSeverity.Error,
            [new CompositionIssueReference(refusalCause, CompositionIssueSeverity.Error, new CompositionIssueBlockerDetail(blocker), [])],
            new CompositionIssueReadinessTarget(blocker.NextAction, SourceSlot));

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, availability), [slot]);

        AssertCompleteFindingSnapshot(identity,
            [refusal,
                ExpectedFinding(identity, inputCause with { Location = errorLocation }, CompositionIssueSeverity.Error, slot.Inspection,
                    CompiledInputArtifactInspectionNextAction.None, errorLocation),
                ExpectedFinding(identity, inputCause with { Location = warningLocation }, CompositionIssueSeverity.Warning, null,
                    CompiledInputArtifactInspectionNextAction.None, warningLocation)], snapshot);
        Assert.Equal(refusal.OccurrenceId, snapshot.FindOccurrence(refusalCause));
        Assert.True(slot.BlocksBuild);
        Assert.False(availability.IsAvailable);
        Assert.Equal(CompositionIssueSeverity.Error, blocker.Severity);
    }

    /// <summary>Bank forwarding keeps every evaluated range, its existing coordinate projection and its operation.</summary>
    [Fact]
    public void BankProjectionRetainsBothSameCodeRangeFindings()
    {
        CompiledReferenceBank bank = SyntheticReferenceBank();
        CompositionIssue issue = new("input.same", "Range failure.", "same-rule");
        InputDiagnosticEvidence firstEvidence = new("reference", null, null, new ByteRange(0, 2), 0xAA);
        InputDiagnosticEvidence secondEvidence = new("reference", null, null, new ByteRange(2, 2), 0xBB);
        CompiledInputArtifactInspectionResult local = new("reference", "local-slot", 6, Hash, 6, [6], new ByteRange(0, 6), Hash,
            null, CompiledInputArtifactInspectionSeverity.Blocking, issue.Code, true, CompiledInputArtifactInspectionNextAction.None)
        {
            IssueOperationId = "same-rule",
            AdmissionIssue = issue,
            DiagnosticEvidence = firstEvidence,
            Findings =
            [
                new(new("local-slot", "reference", issue.Code, new ByteRange(0, 2), "same-rule"),
                    CompositionIssueSeverity.Error, CompiledInputArtifactInspectionNextAction.None, firstEvidence, issue),
                new(new("local-slot", "reference", issue.Code, new ByteRange(2, 2), "same-rule"),
                    CompositionIssueSeverity.Error, CompiledInputArtifactInspectionNextAction.None, secondEvidence, issue),
            ],
        };
        CompiledInputArtifactInspectionResult outer = new("outer-reference", "base", 12, Hash, 12, [12], new ByteRange(0, 12), Hash,
            null, CompiledInputArtifactInspectionSeverity.Valid, InputArtifactInspectionIssueCodes.Ready, false,
            CompiledInputArtifactInspectionNextAction.None);

        CompiledInputArtifactInspectionResult projected = CompiledReferenceBankInspection.ProjectFinding(bank, local, outer, 12);
        AuthoringInputSlotStatus slot = new(Route, Token, Identity.Revision, Hash, Hash,
            new InputSelectionMemberReadiness("base", true, ResolvedChildReadiness.Ready, true, null, null),
            outer.AddressSpaceId, AuthoringSlotLifecycle.Error, null, projected);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [slot]);

        CompositionIssueLocation firstLocation = new("reference", "base", operationId: "b-bank/same-rule", sourceRange: new ByteRange(6, 2));
        CompositionIssueLocation secondLocation = new("reference", "base", operationId: "b-bank/same-rule", sourceRange: new ByteRange(8, 2));
        CompositionIssueCauseRef firstCause = new(CompositionIssueSource.Input, issue.Code, "base", Location: firstLocation);
        AssertCompleteFindingSnapshot(Identity,
            [ExpectedFinding(Identity, firstCause, CompositionIssueSeverity.Error, projected,
                CompiledInputArtifactInspectionNextAction.None, firstLocation),
                ExpectedFinding(Identity, firstCause with { Location = secondLocation }, CompositionIssueSeverity.Error, null,
                    CompiledInputArtifactInspectionNextAction.None, secondLocation)], snapshot);
        Assert.Equal([new CompiledInputArtifactFindingIdentity("base", "reference", issue.Code, new ByteRange(6, 2), "b-bank/same-rule"),
            new CompiledInputArtifactFindingIdentity("base", "reference", issue.Code, new ByteRange(8, 2), "b-bank/same-rule")],
            projected.Findings.Select(static finding => finding.Identity));
        Assert.Equal(new InputDiagnosticEvidence("reference", null, null, new ByteRange(6, 2), 0xAA), projected.DiagnosticEvidence);
        Assert.Equal(local.Severity, projected.Severity);
        Assert.Equal(local.BlocksBuild, projected.BlocksBuild);
    }

    /// <summary>A summary without a typed issue retains the existing bank operation and outer slot location.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("local-operation")]
    public void BankSummaryWithoutAnIssueRetainsOperationAndOuterSlot(string? operationId)
    {
        CompiledReferenceBank bank = SyntheticReferenceBank();
        CompiledInputArtifactInspectionResult local = new("reference", "local-slot", 5, Hash, 6, [6], null, null,
            null, CompiledInputArtifactInspectionSeverity.Blocking, "input.short", true,
            CompiledInputArtifactInspectionNextAction.SelectCompatibleInput)
        {
            IssueOperationId = operationId,
        };
        local = local with { Findings = [CompiledInputArtifactInspectionFinding.FromSummary(local)] };
        CompiledInputArtifactInspectionResult outer = new("outer-reference", "base", 12, Hash, 12, [12], new ByteRange(0, 12), Hash,
            null, CompiledInputArtifactInspectionSeverity.Valid, InputArtifactInspectionIssueCodes.Ready, false,
            CompiledInputArtifactInspectionNextAction.None);

        CompiledInputArtifactInspectionResult projected = CompiledReferenceBankInspection.ProjectFinding(bank, local, outer, 12);
        AuthoringInputSlotStatus slot = new(Route, Token, Identity.Revision, Hash, Hash,
            new InputSelectionMemberReadiness("base", true, ResolvedChildReadiness.Ready, true, null, null),
            outer.AddressSpaceId, AuthoringSlotLifecycle.Error, null, projected);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [slot]);

        CompositionIssueLocation location = new("outer-reference", "base", operationId: $"b-bank/{operationId}");
        AssertCompleteFindingSnapshot(Identity,
            [ExpectedFinding(Identity, new(CompositionIssueSource.Input, "input.short", "base", Location: location),
                CompositionIssueSeverity.Error, projected, CompiledInputArtifactInspectionNextAction.SelectCompatibleInput, location)], snapshot);
        CompiledInputArtifactInspectionFinding finding = Assert.Single(projected.Findings);
        Assert.Equal($"b-bank/{operationId}", finding.Identity.SubjectId);
        Assert.Null(finding.Issue);
        Assert.Null(projected.AdmissionIssue);
    }
}
