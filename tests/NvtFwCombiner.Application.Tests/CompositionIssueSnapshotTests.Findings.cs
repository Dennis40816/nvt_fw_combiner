// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionIssueSnapshotTests
{
    /// <summary>One slot retains both rule severities and pairs each location with its own action.</summary>
    [Fact]
    public void OneSlotPublishesWarningAndErrorWithTheirOwnTypedFacts()
    {
        (AuthoringInputSlotStatus slot, CompositionIssueSnapshotIdentity identity) = InspectFindingSlot(
            [0xAA, 0xAA, 0xBB, 0xBB],
            [FindingRule("warning-rule", CompiledValidationSeverity.Warning, "input.warning", new ByteRange(2, 2)),
                FindingRule("error-rule", CompiledValidationSeverity.Error, "input.error", new ByteRange(0, 2))]);
        CompositionIssueLocation errorLocation = new(SourceSpace, SourceSlot, operationId: "error-rule", sourceRange: new ByteRange(0, 2));
        CompositionIssueLocation warningLocation = new(SourceSpace, SourceSlot, operationId: "warning-rule", sourceRange: new ByteRange(2, 2));
        CompositionIssueCauseRef errorCause = new(CompositionIssueSource.Input, "input.error", SourceSlot, Location: errorLocation);
        CompositionIssueCauseRef warningCause = new(CompositionIssueSource.Input, "input.warning", SourceSlot, Location: warningLocation);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [slot]);

        AssertCompleteFindingSnapshot(identity,
            [ExpectedFinding(identity, errorCause, CompositionIssueSeverity.Error, slot.Inspection,
                CompiledInputArtifactInspectionNextAction.None, errorLocation),
                ExpectedFinding(identity, warningCause, CompositionIssueSeverity.Warning, null,
                    CompiledInputArtifactInspectionNextAction.None, warningLocation)], snapshot);
        Assert.True(slot.BlocksBuild);
        Assert.Equal(AuthoringSlotLifecycle.Error, slot.InspectionLifecycle);
    }

    /// <summary>Two ranges from the same rule and code remain separate members of one complete group.</summary>
    [Fact]
    public void SameCodeRangeFindingsRemainSeparateOnOneSlot()
    {
        (AuthoringInputSlotStatus slot, CompositionIssueSnapshotIdentity identity) = InspectFindingSlot(
            [0xAA, 0xAA, 0xBB, 0xBB],
            [FindingRule("same-rule", CompiledValidationSeverity.Warning, "input.same", new ByteRange(0, 2), new ByteRange(2, 2))]);
        CompositionIssueLocation firstLocation = new(SourceSpace, SourceSlot, operationId: "same-rule", sourceRange: new ByteRange(0, 2));
        CompositionIssueLocation secondLocation = new(SourceSpace, SourceSlot, operationId: "same-rule", sourceRange: new ByteRange(2, 2));
        CompositionIssueCauseRef firstCause = new(CompositionIssueSource.Input, "input.same", SourceSlot, Location: firstLocation);
        CompositionIssueCauseRef secondCause = firstCause with { Location = secondLocation };

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [slot]);

        AssertCompleteFindingSnapshot(identity,
            [ExpectedFinding(identity, firstCause, CompositionIssueSeverity.Warning, slot.Inspection,
                CompiledInputArtifactInspectionNextAction.None, firstLocation),
                ExpectedFinding(identity, secondCause, CompositionIssueSeverity.Warning, null,
                    CompiledInputArtifactInspectionNextAction.None, secondLocation)], snapshot);
        Assert.False(slot.BlocksBuild);
        Assert.Equal(AuthoringSlotLifecycle.Warning, slot.InspectionLifecycle);
    }

    /// <summary>The covered range survives a short-file refusal; the uncovered range has no finding.</summary>
    [Fact]
    public void ShortSourcePublishesOnlyEvaluableRangeFindingsAlongsideItsSummary()
    {
        (AuthoringInputSlotStatus slot, CompositionIssueSnapshotIdentity identity) = InspectFindingSlot(
            [0xAA, 0xAA],
            [FindingRule("covered-rule", CompiledValidationSeverity.Warning, "input.covered", new ByteRange(0, 2), new ByteRange(2, 2))]);
        CompositionIssueLocation summaryLocation = new(SourceSpace, SourceSlot, operationId: SourceSpace, sourceRange: new ByteRange(0, 4));
        CompositionIssueLocation coveredLocation = new(SourceSpace, SourceSlot, operationId: "covered-rule", sourceRange: new ByteRange(0, 2));
        CompositionIssueCauseRef summaryCause = new(CompositionIssueSource.Input, CompositionIssueCodes.InputSourceViewIncomplete,
            SourceSlot, Location: summaryLocation);
        CompositionIssueCauseRef coveredCause = new(CompositionIssueSource.Input, "input.covered", SourceSlot, Location: coveredLocation);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [slot]);

        AssertCompleteFindingSnapshot(identity,
            [ExpectedFinding(identity, coveredCause, CompositionIssueSeverity.Warning, null,
                CompiledInputArtifactInspectionNextAction.None, coveredLocation),
                ExpectedFinding(identity, summaryCause, CompositionIssueSeverity.Error, slot.Inspection,
                    CompiledInputArtifactInspectionNextAction.SelectCompatibleInput, summaryLocation)], snapshot);
        Assert.Equal(new InputDiagnosticEvidence(SourceSpace, 2, 4, new ByteRange(0, 4), null), slot.Inspection!.DiagnosticEvidence);
        Assert.Null(slot.Inspection.AcceptedSnapshotRange);
        Assert.True(slot.BlocksBuild);
    }

    /// <summary>An unreadable source uses the status owner's terminal finding without inventing an inspection.</summary>
    [Fact]
    public void UnreadableSourceRetainsItsCompleteFindingWithoutAnInspection()
    {
        (AuthoringInputSlotStatus slot, CompositionIssueSnapshotIdentity identity) = InspectFindingSlot(null, []);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, InputArtifactInspectionIssueCodes.SourceUnreadable, SourceSlot);
        CompositionIssueLocation location = new(SourceSpace, SourceSlot);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [slot]);

        AssertCompleteFindingSnapshot(identity,
            [ExpectedFinding(identity, cause, CompositionIssueSeverity.Error, null,
                CompiledInputArtifactInspectionNextAction.SelectReadableInput, location)], snapshot);
        Assert.Null(slot.Inspection);
        Assert.Null(slot.FileStamp);
        Assert.Null(slot.AcceptedBytes);
        Assert.True(slot.BlocksBuild);
    }

    /// <summary>An advisory on accepted bytes remains a Warning with its own corrective action.</summary>
    [Fact]
    public void AcceptedInputAdvisoryRetainsWarningAndCorrectiveAction()
    {
        (AuthoringInputSlotStatus slot, CompositionIssueSnapshotIdentity identity) = InspectFindingSlot(
            [0x10, 0x20, 0x30, 0x40], [], ExperienceIds.AbMerge, observeAbVersion: true);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown, SourceSlot);
        CompositionIssueLocation location = new(SourceSpace, SourceSlot);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [slot]);

        AssertCompleteFindingSnapshot(identity,
            [ExpectedFinding(identity, cause, CompositionIssueSeverity.Warning, null,
                CompiledInputArtifactInspectionNextAction.ReviewUnknownVersion, location)], snapshot);
        Assert.Equal(CompiledInputArtifactInspectionSeverity.Valid, slot.Inspection!.Severity);
        Assert.Equal<byte>([0x10, 0x20, 0x30, 0x40], slot.AcceptedBytes!.Value.ToArray());
        Assert.False(slot.BlocksBuild);
    }

    /// <summary>Only the matching summary receives retained inspection evidence and the ignored tail.</summary>
    [Fact]
    public void SummaryOnlyFactsDoNotLeakIntoTheOtherFinding()
    {
        InputDiagnosticEvidence evidence = new("bank-local", null, null, new ByteRange(0, 2), 0xAA);
        CompositionIssue primary = new("input.primary", "Primary.", "primary-rule");
        CompiledInputArtifactInspectionResult inspection = new("source-a", "a", 6, Hash, 4, [4], new ByteRange(0, 4), Hash,
            new ByteRange(4, 2), CompiledInputArtifactInspectionSeverity.Blocking, primary.Code, true,
            CompiledInputArtifactInspectionNextAction.SelectCompatibleInput)
        {
            DiagnosticEvidence = evidence,
            IssueOperationId = primary.OperationId,
            AdmissionIssue = primary,
        };
        CompiledInputArtifactInspectionFinding secondary = new(new("a", "source-a", "input.secondary", new ByteRange(2, 2), "other-rule"),
            CompositionIssueSeverity.Warning, CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength,
            new InputDiagnosticEvidence("source-a", null, null, new ByteRange(2, 2), 0xBB),
            new CompositionIssue("input.secondary", "Secondary.", "other-rule", CompositionIssueSeverity.Warning));
        inspection = inspection with { Findings = [secondary, CompiledInputArtifactInspectionFinding.FromSummary(inspection)] };
        AuthoringInputSlotStatus slot = new(Route, Token, Identity.Revision, Hash, Hash,
            new InputSelectionMemberReadiness("a", true, ResolvedChildReadiness.Ready, true, null, null),
            "source-a", AuthoringSlotLifecycle.Error, null, inspection);
        CompositionIssueLocation summaryLocation = new("bank-local", "a", operationId: "primary-rule", sourceRange: new ByteRange(0, 2));
        CompositionIssueLocation trailingLocation = new("source-a", "a", operationId: "primary-rule", sourceRange: new ByteRange(4, 2));
        CompositionIssueLocation secondaryLocation = new("source-a", "a", operationId: "other-rule", sourceRange: new ByteRange(2, 2));

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [slot]);

        AssertCompleteFindingSnapshot(Identity,
            [ExpectedFinding(Identity, new(CompositionIssueSource.Input, "input.primary", "a", Location: summaryLocation),
                CompositionIssueSeverity.Error, inspection, CompiledInputArtifactInspectionNextAction.SelectCompatibleInput,
                summaryLocation, trailingLocation),
                ExpectedFinding(Identity, new(CompositionIssueSource.Input, "input.secondary", "a", Location: secondaryLocation),
                    CompositionIssueSeverity.Warning, null, CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength,
                    secondaryLocation)], snapshot);
    }

    /// <summary>Opaque owner subjects distinguish findings without being misrepresented as operation references.</summary>
    [Fact]
    public void OpaqueFindingSubjectsRemainDistinctWithoutInventingOperations()
    {
        AuthoringInputSlotStatus original = Slot("a", "input.error", CompiledInputArtifactInspectionSeverity.Blocking);
        CompiledInputArtifactInspectionResult inspection = original.Inspection! with
        {
            Findings =
            [
                .. original.Inspection!.Findings,
                new(new("a", "source-a", "input.same", null, "bank-a/owner"), CompositionIssueSeverity.Warning,
                    CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength, null),
                new(new("a", "source-a", "input.same", null, "bank-b/owner"), CompositionIssueSeverity.Warning,
                    CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength, null),
            ],
        };
        AuthoringInputSlotStatus slot = new(Route, Token, Identity.Revision, Hash, Hash,
            original.SelectionReadiness, original.AddressSpaceId, original.InspectionLifecycle, null, inspection);
        CompositionIssueLocation location = new("source-a", "a");

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [slot]);

        AssertCompleteFindingSnapshot(Identity,
            [ExpectedInput(slot, CompositionIssueSeverity.Error),
                ExpectedFinding(Identity, new(CompositionIssueSource.Input, "input.same", "a", "bank-a/owner"),
                    CompositionIssueSeverity.Warning, null, CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength, location),
                ExpectedFinding(Identity, new(CompositionIssueSource.Input, "input.same", "a", "bank-b/owner"),
                    CompositionIssueSeverity.Warning, null, CompiledInputArtifactInspectionNextAction.ReviewUnexpectedOuterLength, location)], snapshot);
    }
}
