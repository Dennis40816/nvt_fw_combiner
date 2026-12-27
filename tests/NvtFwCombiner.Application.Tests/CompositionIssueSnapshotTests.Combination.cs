// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionIssueSnapshotTests
{
    /// <summary>Two real range findings keep their write keys and join the readiness and naming references.</summary>
    [Fact]
    public void RealRangeFindingsKeepEveryReferenceWriteKeyAndCorrelateReadinessAndNaming()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge, validationRequirements:
            [FindingRule("copy-source", CompiledValidationSeverity.Error, "input.error", new ByteRange(0, 2)),
                FindingRule("missing-content", CompiledValidationSeverity.Warning, "input.warning", new ByteRange(2, 2))]);
        (CompiledInputArtifactInspectionResult inspection, AuthoringInputSlotStatus slot,
            CompositionIssueSnapshotIdentity identity) = InspectPrimaryFinding(capability, [0xAA, 0xAA, 0xBB, 0xBB]);
        MemoryLayoutSnapshot layout = CombinationLayout(capability, slot.AuthoringRevision,
            new("copy-source", new("flash", new ByteRange(0, 4)), SourceSlot, SourceSpace, new ByteRange(0, 4), null),
            new("copy-source", new("flash", new ByteRange(4, 4)), SourceSlot, SourceSpace, new ByteRange(0, 4), null));
        CompositionIssueLocation primary = new(SourceSpace, SourceSlot, operationId: "copy-source", sourceRange: new ByteRange(0, 2));
        CompositionIssueLocation secondary = new(SourceSpace, SourceSlot, operationId: "missing-content", sourceRange: new ByteRange(2, 2));
        CompositionIssueCauseRef primaryCause = new(CompositionIssueSource.Input, "input.error", SourceSlot, Location: primary);
        CompositionIssueCauseRef secondaryCause = new(CompositionIssueSource.Input, "input.warning", SourceSlot, Location: secondary);
        CapabilityActionBlocker blocker = new(CapabilityActionReadinessIssueCodes.InputBlocked,
            CapabilityReadinessDimension.Input, SourceSlot, "Correct the input.", CapabilityReadinessNextAction.CorrectInput)
        {
            Cause = new(CompositionIssueSource.Input, "input.error", SourceSlot),
        };
        CompositionIssue namingIssue = new("naming.invalid-input", "Invalid naming source.", severity: CompositionIssueSeverity.Error);
        CompositionOutputNamePreview naming = new("test.bin", null, [namingIssue], [new(namingIssue, primaryCause, "dp", primary)]);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, Availability(blocker)), [slot], naming: new(identity, naming), memoryLayout: layout);

        CompositionIssueLocation[] primaryLocations = [primary,
            new(outputWriteKey: new("copy-source", new("flash", new ByteRange(0, 4)), new(SourceSpace, new ByteRange(0, 4)))),
            new(outputWriteKey: new("copy-source", new("flash", new ByteRange(4, 4)), new(SourceSpace, new ByteRange(0, 4))))];
        CompositionIssueCauseRef inputReference = new(CompositionIssueSource.Input, "input.error", SourceSlot);
        CompositionIssueCauseRef namingReference = new(CompositionIssueSource.OutputNaming, "naming.invalid-input", "dp");
        CompositionIssueCauseRef readinessReference = new(CompositionIssueSource.Capability,
            CapabilityActionReadinessIssueCodes.InputBlocked, SourceSlot, "Input");
        CompositionIssueOccurrence[] expected = [
            new(new(identity, primaryCause), CompositionIssueSeverity.Error,
                [new(inputReference, CompositionIssueSeverity.Error,
                    new CompositionIssueInputDetail(inspection, CompiledInputArtifactInspectionNextAction.None), primaryLocations),
                    new(namingReference, CompositionIssueSeverity.Error, new CompositionIssueNamingDetail(namingIssue), primaryLocations),
                    new(readinessReference, CompositionIssueSeverity.Error, new CompositionIssueBlockerDetail(blocker), [])],
                new CompositionIssueSlotTarget(SourceSlot)),
            ExpectedFinding(identity, secondaryCause, CompositionIssueSeverity.Warning, null,
                CompiledInputArtifactInspectionNextAction.None, secondary)];
        Assert.Equal<CompiledInputArtifactFindingIdentity>([
            new(SourceSlot, SourceSpace, "input.error", new ByteRange(0, 2), "copy-source"),
            new(SourceSlot, SourceSpace, "input.warning", new ByteRange(2, 2), "missing-content")],
            slot.InspectionFindings.Select(static finding => finding.Identity));
        Assert.Equal(2, snapshot.Occurrences.Count);
        Assert.Equal(2, snapshot.Groups.Count);
        Assert.Equivalent(expected, snapshot.Occurrences, strict: true);
        Assert.Equal([new CompositionIssueOccurrenceId(identity, primaryCause), new(identity, secondaryCause)],
            snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId));
        Assert.Equal([inputReference, namingReference, readinessReference, new(CompositionIssueSource.Input, "input.warning", SourceSlot)],
            snapshot.Occurrences.SelectMany(static occurrence => occurrence.References).Select(static reference => reference.Cause));
        Assert.Equal(primaryLocations, snapshot.Occurrences[0].References[0].Locations);
        Assert.Equal(primaryLocations, snapshot.Occurrences[0].References[1].Locations);
        Assert.Empty(snapshot.Occurrences[0].References[2].Locations);
        Assert.Equal([secondary], snapshot.Occurrences[1].References[0].Locations);
        CompositionIssueGroup[] groups = [
            new(new("input.error", CompositionIssueSeverity.Error, ""), [new(identity, primaryCause)]),
            new(new("input.warning", CompositionIssueSeverity.Warning, ""), [new(identity, secondaryCause)])];
        Assert.Equivalent(groups, snapshot.Groups, strict: true);
        Assert.Equal(groups.Select(static group => group.Key), snapshot.Groups.Select(static group => group.Key));
        Assert.Equal(groups.SelectMany(static group => group.Members), snapshot.Groups.SelectMany(static group => group.Members));
        Assert.Empty(snapshot.PendingReasons);
    }

    /// <summary>Bank findings keep their own coordinates and write keys, with and without evidence.</summary>
    [Theory]
    [InlineData("reference", 6, 8, 10)]
    [InlineData("replacement", 0, 2, 4)]
    public void TwoBankFindingsKeepPrimarySecondaryAndEvidenceFreeTailCoordinatesAndKeys(
        string space, long secondPrimaryStart, long secondSecondaryStart, long tailStart)
    {
        ResolvedCapability capability = CreateFixture(CompositionKind.Merge).Capability;
        CompiledReferenceBank secondBank = SyntheticReferenceBank();
        CompiledReferenceBank firstBank = new("a-bank", "a-work", new ByteRange(0, 6), secondBank.Reference, secondBank.LocalComposition);
        CompositionIssue primaryIssue = new("input.primary", "Primary range.", "check", CompositionIssueSeverity.Warning);
        InputDiagnosticEvidence primaryEvidence = new(space, null, null, new ByteRange(0, 2), 0xAA);
        InputDiagnosticEvidence secondaryEvidence = new(space, null, null, new ByteRange(2, 2), 0xBB);
        CompiledInputArtifactInspectionResult local = new(space, "local-slot", 6, Hash, 6, [6], new ByteRange(0, 6), Hash, null)
        {
            IssueOperationId = "check",
            DiagnosticEvidence = primaryEvidence,
            Findings = [
                new(new("local-slot", space, "input.primary", new ByteRange(0, 2), "check"), CompositionIssueSeverity.Warning,
                    CompiledInputArtifactInspectionNextAction.None, primaryEvidence, primaryIssue),
                new(new("local-slot", space, "input.secondary", new ByteRange(2, 2), "secondary"), CompositionIssueSeverity.Warning,
                    CompiledInputArtifactInspectionNextAction.None, secondaryEvidence,
                    new("input.secondary", "Secondary range.", "secondary", CompositionIssueSeverity.Warning))],
        };
        local = local with { PrimaryFinding = local.Findings[0] };
        CompositionIssue error = new("input.primary", "Primary range.", "check");
        CompiledInputArtifactInspectionResult secondLocal = local with
        {
            AdmissionIssue = error,
            Findings = [local.Findings[0] with { Severity = CompositionIssueSeverity.Error, Issue = error }, local.Findings[1],
                new(new("local-slot", space, "input.tail", new ByteRange(4, 2), space), CompositionIssueSeverity.Warning,
                    CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes, null)],
        };
        secondLocal = secondLocal with { PrimaryFinding = secondLocal.Findings[0] };
        CompiledInputArtifactInspectionResult outer = new("outer-reference", "base", 12, Hash, 12, [12], new ByteRange(0, 12), Hash,
            null);
        CompiledInputArtifactInspectionResult first = CompiledReferenceBankInspection.ProjectFinding(firstBank, local, outer, 12);
        CompiledInputArtifactInspectionResult projected = CompiledReferenceBankInspection.ProjectFinding(secondBank, secondLocal, first, 12);
        AuthoringInputSlotStatus slot = new(capability.Identity, capability.ResolutionToken, Identity.Revision, Hash, Hash,
            new InputSelectionMemberReadiness("base", true, ResolvedChildReadiness.Ready, true, null, null),
            "outer-reference", AuthoringSlotLifecycle.Error, null, projected);
        CompositionIssueSnapshotIdentity identity = new(slot.WorkflowId, slot.RouteId, slot.AuthoringRevision,
            slot.ResolutionToken, CompositionIssueStage.Authoring);
        MemoryLayoutSnapshot layout = CombinationLayout(capability, slot.AuthoringRevision,
            new("a-bank/check", new("flash", new ByteRange(0, 2)), "base", space, new ByteRange(0, 2), "a-bank"),
            new("a-bank/secondary", new("flash", new ByteRange(2, 2)), "base", space, new ByteRange(2, 2), "a-bank"),
            new("b-bank/check", new("flash", new ByteRange(8, 2)), "base", space, new ByteRange(secondPrimaryStart, 2), "b-bank"),
            new("b-bank/secondary", new("flash", new ByteRange(10, 2)), "base", space, new ByteRange(secondSecondaryStart, 2), "b-bank"),
            new("b-bank/tail", new("flash", new ByteRange(12, 2)), "base", space, new ByteRange(tailStart, 2), "b-bank"));

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, Availability()), [slot], memoryLayout: layout);

        CompositionIssueLocation aPrimary = new(space, "base", operationId: "a-bank/check", sourceRange: new ByteRange(0, 2));
        CompositionIssueLocation bPrimary = new(space, "base", operationId: "b-bank/check", sourceRange: new ByteRange(secondPrimaryStart, 2));
        CompositionIssueLocation aSecondary = new(space, "base", operationId: "a-bank/secondary", sourceRange: new ByteRange(2, 2));
        CompositionIssueLocation bSecondary = new(space, "base", operationId: "b-bank/secondary", sourceRange: new ByteRange(secondSecondaryStart, 2));
        CompositionIssueLocation tail = new(space, "base", sourceRange: new ByteRange(tailStart, 2));
        CompositionIssueOccurrence[] expected = [
            ExpectedFinding(identity, new(CompositionIssueSource.Input, "input.primary", "base", Location: aPrimary),
                CompositionIssueSeverity.Warning, null, CompiledInputArtifactInspectionNextAction.None, aPrimary,
                new(outputWriteKey: new("a-bank/check", new("flash", new ByteRange(0, 2)), new(space, new ByteRange(0, 2))))),
            ExpectedFinding(identity, new(CompositionIssueSource.Input, "input.primary", "base", Location: bPrimary),
                CompositionIssueSeverity.Error, projected, CompiledInputArtifactInspectionNextAction.None, bPrimary,
                new(outputWriteKey: new("b-bank/check", new("flash", new ByteRange(8, 2)), new(space, new ByteRange(secondPrimaryStart, 2))))),
            ExpectedFinding(identity, new(CompositionIssueSource.Input, "input.secondary", "base", Location: aSecondary),
                CompositionIssueSeverity.Warning, null, CompiledInputArtifactInspectionNextAction.None, aSecondary,
                new(outputWriteKey: new("a-bank/secondary", new("flash", new ByteRange(2, 2)), new(space, new ByteRange(2, 2))))),
            ExpectedFinding(identity, new(CompositionIssueSource.Input, "input.secondary", "base", Location: bSecondary),
                CompositionIssueSeverity.Warning, null, CompiledInputArtifactInspectionNextAction.None, bSecondary,
                new(outputWriteKey: new("b-bank/secondary", new("flash", new ByteRange(10, 2)), new(space, new ByteRange(secondSecondaryStart, 2))))),
            ExpectedFinding(identity, new(CompositionIssueSource.Input, "input.tail", "base", $"b-bank/{space}", tail),
                CompositionIssueSeverity.Warning, null, CompiledInputArtifactInspectionNextAction.ReviewIgnoredTrailingBytes, tail,
                new(outputWriteKey: new("b-bank/tail", new("flash", new ByteRange(12, 2)), new(space, new ByteRange(tailStart, 2)))))];
        Assert.Null(secondLocal.Findings[2].DiagnosticEvidence);
        Assert.Equivalent(expected, snapshot.Occurrences, strict: true);
        Assert.Equal(expected.Select(static occurrence => occurrence.OccurrenceId), snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId));
        Assert.Equal(expected.SelectMany(static occurrence => occurrence.References).Select(static reference => reference.Cause),
            snapshot.Occurrences.SelectMany(static occurrence => occurrence.References).Select(static reference => reference.Cause));
        Assert.Equal(expected.SelectMany(static occurrence => occurrence.References).SelectMany(static reference => reference.Locations),
            snapshot.Occurrences.SelectMany(static occurrence => occurrence.References).SelectMany(static reference => reference.Locations));
        Assert.Empty(snapshot.PendingReasons);
    }

    /// <summary>A Checking slot keeps its warning beside the pending reason, and an older revision is rejected.</summary>
    [Fact]
    public void CheckingRetainsWarningAndScopedInspectionRunningWithLayoutButRejectsOlderSlotRevision()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge,
            validationRequirement: FindingRule("copy-source", CompiledValidationSeverity.Warning, "input.warning", new ByteRange(0, 2)));
        (CompiledInputArtifactInspectionResult inspection, AuthoringInputSlotStatus retained,
            CompositionIssueSnapshotIdentity identity) = InspectPrimaryFinding(capability, [0xAA, 0xAA, 0xBB, 0xCC]);
        AuthoringInputSlotStatus checking = new(capability.Identity, capability.ResolutionToken, retained.AuthoringRevision, Hash, Hash,
            retained.SelectionReadiness, SourceSpace, AuthoringSlotLifecycle.Checking, null, inspection);
        CapabilityActionAvailability readiness = OwnerAvailability(identity,
            [new CapabilityChildReadiness(SourceSlot, ResolvedChildReadiness.PendingInput, inputLifecycle: AuthoringSlotLifecycle.Checking)]);
        CompositionIssueScopedInput<CapabilityActionAvailability> availability = new(identity, readiness);
        MemoryLayoutSnapshot layout = CombinationLayout(capability, checking.AuthoringRevision,
            new MemoryLayoutOutputWrite("copy-source", new("flash", new ByteRange(0, 4)), SourceSlot, SourceSpace, new ByteRange(0, 4), null));

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, availability, [checking], memoryLayout: layout);

        CompositionIssueLocation source = new(SourceSpace, SourceSlot, operationId: "copy-source", sourceRange: new ByteRange(0, 2));
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, "input.warning", SourceSlot, Location: source);
        CompositionIssueOccurrence[] expected = [ExpectedFinding(identity, cause, CompositionIssueSeverity.Warning, inspection,
            CompiledInputArtifactInspectionNextAction.None, source,
            new(outputWriteKey: new("copy-source", new("flash", new ByteRange(0, 4)), new(SourceSpace, new ByteRange(0, 4)))))];
        Assert.Equivalent(expected, snapshot.Occurrences, strict: true);
        Assert.Equal(expected[0].References[0].Locations, Assert.Single(Assert.Single(snapshot.Occurrences).References).Locations);
        CompositionIssueGroup[] groups = [new(new("input.warning", CompositionIssueSeverity.Warning, ""), [new(identity, cause)])];
        Assert.Equivalent(groups, snapshot.Groups, strict: true);
        Assert.Equal(groups.Select(static group => group.Key), snapshot.Groups.Select(static group => group.Key));
        Assert.Equal(groups.SelectMany(static group => group.Members), snapshot.Groups.SelectMany(static group => group.Members));
        Assert.Equal([new CompositionIssuePendingReason(CompositionIssuePendingKind.InspectionRunning,
            new(CompositionIssueSource.Capability, CapabilityActionReadinessIssueCodes.InputPending, SourceSlot, "Input"),
            "Load the required input before continuing.", new CompositionIssueReadinessTarget(CapabilityReadinessNextAction.LoadRequiredInput, SourceSlot))],
            snapshot.PendingReasons);
        AuthoringInputSlotStatus older = new(capability.Identity, capability.ResolutionToken, new AuthoringRevision(6), Hash, Hash,
            retained.SelectionReadiness, SourceSpace, AuthoringSlotLifecycle.Checking, null, inspection);
        ArgumentException rejection = Assert.Throws<ArgumentException>(() =>
            CompositionIssueSnapshotProjector.Project(identity, availability, [older], memoryLayout: layout));
        Assert.Equal("inputSlots", rejection.ParamName);
    }

    private static MemoryLayoutSnapshot CombinationLayout(ResolvedCapability capability, AuthoringRevision revision,
        params MemoryLayoutOutputWrite[] writes)
    {
        CapabilityRouteIdentity route = capability.Identity;
        CompiledInputContract contract = capability.CompiledComposition.V2Details.InputContract;
        // A per-binding slot publishes one state per binding, under the binding's address space.
        AuthoringSlotState[] slots = [.. contract.Slots.SelectMany(requirement => contract.SpaceBindings
                .Where(binding => binding.SlotId == requirement.SlotId &&
                    binding.InstancePolicy == CompiledInputInstancePolicy.PerBinding)
                .Select(static binding => binding.AddressSpaceId)
                .DefaultIfEmpty(requirement.SlotId))
            .Select(static id => new AuthoringSlotState(id, null, null, AuthoringSlotLifecycle.Empty, null))];
        ActiveSessionSnapshot session = new(route.WorkflowId,
            new(route.RouteId, capability.CapabilityFingerprint, null, capability.ResolutionToken, revision),
            true, route.IcId, route.IcCountVariant, route.MapVariant,
            [route.IcId], [route.IcCountVariant], slots, null, null, []);
        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(capability, session, null);
        // Published write facts isolate the issue join, as in CompositionIssueCoordinateTests.
        return new MemoryLayoutSnapshot(capability, session,
            layout.Capacity, layout.BeforeSegments, layout.AfterSegments, layout.PendingItems, layout.SectionLocators, layout.Banks,
            new MemoryLayoutProjectedFacts(layout.ReadOnlyRanges, layout.DpVersionLocations, layout.Steps,
                MemoryLayoutFactSet<MemoryLayoutOutputWrite>.Known(writes)));
    }
}
