// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests.Authoring;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionIssueSnapshotTests
{
    /// <summary>A blocked prerequisite may coexist with an inspected non-blocking version advisory.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BlockedPrerequisiteKeepsWarningAdvisoryAndOwnError(bool compiledSession)
    {
        ResolvedCapability capability = AuthoringInputSlotInspectionTestSupport.CreateCapability(
            ExperienceIds.AbMerge, observeAbVersion: true);
        AuthoringRevision revision = new(7);
        string slotId = AuthoringInputSlotInspectionTestSupport.SourceSlot;
        InputSelectionMemberReadiness selection = new(slotId, true, ResolvedChildReadiness.Ready, true, null, null);
        byte[] source = [0x10, 0x20, 0x30, 0x40];
        AuthoringInputSlotStatus inspected = AuthoringInputSlotInspectionService.Inspect(capability, revision, selection,
            AuthoringInputSlotInspectionTestSupport.SourceSpace, source);
        AuthoringInputSlotStatus blocked = new(capability.Identity, capability.ResolutionToken, revision,
            capability.CapabilityFingerprint, capability.CompiledComposition.CompilationFingerprint,
            selection with { Readiness = ResolvedChildReadiness.Blocked, Reason = "Prerequisite is blocked." },
            inspected.AddressSpaceId, inspected.InspectionLifecycle, inspected.FileStamp, inspected.Inspection,
            observation: inspected.Observation);
        CapabilityRouteIdentity route = capability.Identity;
        ActiveSessionSnapshot session = new(route.WorkflowId, capability.ResolutionToken, revision, route.RouteId,
            capability.CapabilityFingerprint, true, route.IcId, route.IcCountVariant, route.MapVariant,
            [route.IcId], [route.IcCountVariant],
            [new AuthoringSlotState(slotId, "input.bin", inspected.FileStamp, AuthoringSlotLifecycle.Warning)],
            null, null, [], capability.CompiledComposition.CompilationFingerprint,
            compiledSession ? capability : null, [blocked]);
        CompositionIssueSnapshotIdentity identity = new(route.WorkflowId, route.RouteId, revision,
            capability.ResolutionToken, CompositionIssueStage.Authoring);

        CapabilityActionAvailability availability = ActiveSessionBuildBlockerResolver.ResolveBuildAvailability(session, route.WorkflowId);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, availability), [blocked]);

        CapabilityActionBlocker blocker = Assert.Single(availability.Blockers);
        CompositionIssueOccurrence warning = Assert.Single(snapshot.Occurrences,
            static occurrence => occurrence.Severity == CompositionIssueSeverity.Warning);
        CompositionIssueOccurrence error = Assert.Single(snapshot.Occurrences,
            static occurrence => occurrence.Severity == CompositionIssueSeverity.Error);
        Assert.Equal(2, snapshot.Occurrences.Count);
        Assert.Equal(InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown, blocked.InspectionIssueCode);
        Assert.Equal(InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown, warning.OccurrenceId.Cause.Code);
        Assert.Equal(CompositionIssueSeverity.Warning, Assert.Single(warning.References).Severity);
        _ = Assert.IsType<CompositionIssueInputDetail>(Assert.Single(warning.Details));
        Assert.Equal(new CompositionIssueCauseRef(CompositionIssueSource.Capability, blocker.Code, slotId, "Input"),
            error.OccurrenceId.Cause);
        Assert.Same(blocker, Assert.IsType<CompositionIssueBlockerDetail>(Assert.Single(error.Details)).Blocker);
        Assert.Equal(new CompositionIssueReadinessTarget(blocker.NextAction, slotId), error.NavigationTarget);
        Assert.Equal(error.OccurrenceId, snapshot.FindOccurrence(error.OccurrenceId.Cause));
        Assert.Equal(new CompositionIssueGroupKey(blocker.Code, CompositionIssueSeverity.Error, "Input"),
            Assert.Single(snapshot.Groups, static group => group.Key.Severity == CompositionIssueSeverity.Error).Key);
        Assert.Equal(CapabilityActionReadinessIssueCodes.InputBlocked, blocker.Code);
        Assert.Equal(CompositionIssueSeverity.Error, blocker.Severity);
        Assert.Equal("Prerequisite is blocked.", blocker.Message);
        Assert.False(blocked.BlocksBuild);
        Assert.False(availability.IsAvailable);
        Assert.Empty(snapshot.PendingReasons);
    }

    /// <summary>Null and named local operations use the same existing bank prefix on every reporting surface.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("rule")]
    public void BankFindingKeepsInspectionAndNamingOperationIdentity(string? operationId)
    {
        AuthoringInputSlotStatus original = Slot("base", "local.blocked", CompiledInputArtifactInspectionSeverity.Blocking);
        CompositionIssue issue = new("local.blocked", "Local finding.", operationId);
        CompiledInputArtifactInspectionResult local = original.Inspection! with
        {
            IssueOperationId = operationId,
            AdmissionIssue = issue,
        };
        CompositionPlan plan = new(ImageInitialization.Reference("output", "reference", 6),
            [new AddressSpace("reference", 6, AddressSpaceMutability.Immutable),
                new AddressSpace("output", 6, AddressSpaceMutability.Mutable)], []);
        CompiledComposition composition = CompiledCompositionTestFactory.Create(plan,
            new TestCompiledCompositionIdentity("synthetic", "1.0.0", "NT-SYNTHETIC", ExperienceIds.CtrlRamReplace,
                ExperienceIds.CtrlRamReplace, CompositionKind.Replace), "test.bin");
        CompiledReferenceBank bank = new("b-bank", "bank-work", new ByteRange(6, 6),
            new FirmwareArtifactPayload("ab-replace/b/reference", new byte[6]).Identity, composition);

        CompiledInputArtifactInspectionResult projected = CompiledReferenceBankInspection.ProjectFinding(
            bank, local, original.Inspection!, 12);
        CompositionIssue projectedIssue = Assert.IsType<CompositionIssue>(projected.AdmissionIssue);
        AuthoringInputSlotStatus slot = new(Route, Token, Identity.Revision, Hash, Hash,
            original.SelectionReadiness, original.AddressSpaceId, original.InspectionLifecycle, null, projected);
        CompositionOutputNameIssueCause namingCause = CompositionOutputNameIssueCause.FromInput(projectedIssue,
            slot.SlotId, slot.AddressSpaceId, projected.IgnoredTrailingRange);
        CompositionOutputNamePreview naming = new("test.bin", null, [projectedIssue], [namingCause]);
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [slot], naming: new(Identity, naming));

        Assert.Equal($"b-bank/{operationId}", projected.IssueOperationId);
        Assert.Equal(projectedIssue.OperationId, projected.IssueOperationId);
        Assert.Equivalent(new CompositionIssue(issue.Code, "b-bank: Local finding.", $"b-bank/{operationId}", issue.Severity),
            projectedIssue, strict: true);
        Assert.Equal(local.BlocksBuild, projected.BlocksBuild);
        Assert.Equal(local.Severity, projected.Severity);
        CompositionIssueOccurrence occurrence = Assert.Single(snapshot.Occurrences);
        Assert.Equal(namingCause.Cause, occurrence.OccurrenceId.Cause);
        Assert.Equal(2, occurrence.References.Count);
        Assert.Equal([CompositionIssueSource.Input, CompositionIssueSource.OutputNaming],
            occurrence.References.Select(static reference => reference.Cause.Source));
        Assert.Same(projectedIssue, Assert.IsType<CompositionIssueNamingDetail>(occurrence.References[1].Detail).Issue);
        Assert.Equal([occurrence.OccurrenceId], Assert.Single(snapshot.Groups).Members);
    }

    /// <summary>Every identity field, including nullable location fields, has a stable ordinal ordering.</summary>
    public static TheoryData<int> CauseOrderingCases => [.. Enumerable.Range(0, 14)];

    private static (CompositionIssueCauseRef First, CompositionIssueCauseRef Second) OrderingCase(int field)
    {
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, "same.code", "slot", "variant");
        return field switch
        {
            0 => (cause with { Source = CompositionIssueSource.Capability }, cause),
            1 => (cause with { SubjectId = "Z" }, cause with { SubjectId = "a" }),
            2 => (cause with { Code = "a" }, cause with { Code = "b" }),
            3 => (cause with { Variant = "a" }, cause with { Variant = "b" }),
            4 => (cause, cause with { Location = new CompositionIssueLocation("space") }),
            5 => (cause with { Location = new CompositionIssueLocation("a") }, cause with { Location = new CompositionIssueLocation("b") }),
            6 => (cause with { Location = new CompositionIssueLocation("space", "a") }, cause with { Location = new CompositionIssueLocation("space", "b") }),
            7 => (cause with { Location = new CompositionIssueLocation("space", mappingId: "a") }, cause with { Location = new CompositionIssueLocation("space", mappingId: "b") }),
            8 => (cause with { Location = new CompositionIssueLocation("space", operationId: "a") }, cause with { Location = new CompositionIssueLocation("space", operationId: "b") }),
            9 => (cause with { Location = new CompositionIssueLocation("space", regionId: "a") }, cause with { Location = new CompositionIssueLocation("space", regionId: "b") }),
            10 => (cause with { Location = new CompositionIssueLocation("space", sourceRange: new ByteRange(0, 2)) }, cause with { Location = new CompositionIssueLocation("space", sourceRange: new ByteRange(1, 2)) }),
            11 => (cause with { Location = new CompositionIssueLocation("space", sourceRange: new ByteRange(0, 2)) }, cause with { Location = new CompositionIssueLocation("space", sourceRange: new ByteRange(0, 3)) }),
            12 => (cause with { Location = new CompositionIssueLocation("space", outputRange: new ByteRange(0, 2)) }, cause with { Location = new CompositionIssueLocation("space", outputRange: new ByteRange(1, 2)) }),
            13 => (cause with { Location = new CompositionIssueLocation("space", outputRange: new ByteRange(0, 2)) }, cause with { Location = new CompositionIssueLocation("space", outputRange: new ByteRange(0, 3)) }),
            _ => throw new ArgumentOutOfRangeException(nameof(field)),
        };
    }

    /// <summary>Reversing input order cannot change occurrence, group-member or pending order.</summary>
    [Theory]
    [MemberData(nameof(CauseOrderingCases))]
    public void SnapshotOrderingUsesEveryCauseIdentityField(int field)
    {
        (CompositionIssueCauseRef first, CompositionIssueCauseRef second) = OrderingCase(field);
        CompositionIssue firstIssue = new("name.warning", "First.", severity: CompositionIssueSeverity.Warning);
        CompositionIssue secondIssue = new("name.warning", "Second.", severity: CompositionIssueSeverity.Warning);
        CompositionOutputNamePreview forwardNaming = new("test.bin", null, [firstIssue, secondIssue],
            [new(firstIssue, first, "first"), new(secondIssue, second, "second")]);
        CompositionOutputNamePreview reverseNaming = new("test.bin", null, [secondIssue, firstIssue],
            [new(secondIssue, second, "second"), new(firstIssue, first, "first")]);
        CompositionIssuePendingReason firstPending = new(CompositionIssuePendingKind.RequiredInput, first);
        CompositionIssuePendingReason secondPending = new(CompositionIssuePendingKind.RequiredInput, second);

        CompositionIssueSnapshot forward = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [],
            naming: new(Identity, forwardNaming), transientReasons: [firstPending, secondPending]);
        CompositionIssueSnapshot reverse = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [],
            naming: new(Identity, reverseNaming), transientReasons: [secondPending, firstPending]);

        Assert.Equal([first, second], forward.Occurrences.Select(static occurrence => occurrence.OccurrenceId.Cause));
        Assert.Equal(forward.Occurrences.Select(static occurrence => occurrence.OccurrenceId),
            reverse.Occurrences.Select(static occurrence => occurrence.OccurrenceId));
        Assert.Equal([first, second], forward.PendingReasons.Select(static reason => reason.Cause));
        Assert.Equal(forward.PendingReasons, reverse.PendingReasons);
        Assert.Equal(forward.Groups.SelectMany(static group => group.Members), reverse.Groups.SelectMany(static group => group.Members));
    }
}
