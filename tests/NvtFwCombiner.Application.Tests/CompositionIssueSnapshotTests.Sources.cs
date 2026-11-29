// Copyright (c) 2026 Dennis Liu. All rights reserved.
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.Diagnostics;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionIssueSnapshotTests
{
    /// <summary>Two naming tokens and today's slot advisory retain all references to their shared cause.</summary>
    [Fact]
    public void NamingAndInputAdvisoryShareOneOccurrence()
    {
        CompiledInputArtifactObservationResult observation = new([], [new(
            InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown,
            CompiledInputArtifactInspectionNextAction.ReviewUnknownVersion)]);
        AuthoringInputSlotStatus slot = Slot("a", InputArtifactInspectionIssueCodes.Ready,
            CompiledInputArtifactInspectionSeverity.Valid, observation: observation);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown, "a");
        CompositionIssue first = new("output-naming.metadata-unknown", "A token.", "source-a", CompositionIssueSeverity.Warning);
        CompositionIssue second = new("output-naming.metadata-unknown", "B token.", "source-a", CompositionIssueSeverity.Warning);
        CompositionIssueLocation location = new("source-a", "a");
        CompositionOutputNamePreview naming = new("test.bin", null, [first, second],
            [new(first, cause, "dp-a", location), new(second, cause, "dp-b", location)]);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [slot], naming: new(Identity, naming));

        CompositionIssueOccurrence[] expected = [new(new CompositionIssueOccurrenceId(Identity, cause),
            CompositionIssueSeverity.Warning,
            [new CompositionIssueReference(cause, CompositionIssueSeverity.Warning,
                new CompositionIssueInputDetail(null, CompiledInputArtifactInspectionNextAction.ReviewUnknownVersion), [location]),
                new CompositionIssueReference(new CompositionIssueCauseRef(CompositionIssueSource.OutputNaming, first.Code, "dp-a"),
                    CompositionIssueSeverity.Warning, new CompositionIssueNamingDetail(first), [location]),
                new CompositionIssueReference(new CompositionIssueCauseRef(CompositionIssueSource.OutputNaming, second.Code, "dp-b"),
                    CompositionIssueSeverity.Warning, new CompositionIssueNamingDetail(second), [location])], new CompositionIssueSlotTarget("a"))];
        Assert.Equivalent(expected, snapshot.Occurrences, strict: true);
        Assert.Equal([new CompositionIssueOccurrenceId(Identity, cause)], Assert.Single(snapshot.Groups).Members);
    }

    /// <summary>General keeps blocker severity and every mapping/slot; no output coordinates are fabricated.</summary>
    [Fact]
    public void GeneralAdmissionRetainsItsBlockerAndKnownMembers()
    {
        GeneralAuthoringAdmissionIssue issue = new("general.overlap", "overlap-a-b", "Owner admission detail.",
            ["b", "a"], new ByteRange(0x20, 4), "input-slot");
        GeneralAuthoringAdmissionResult admission = new(new GeneralMappingDraftState([]), "parent", null, null, [], [], [issue]);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.GeneralAdmission, issue.Code, issue.IssueId);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [], generalAdmission: new(Identity, admission));

        CompositionIssueOccurrence[] expected = [new(new CompositionIssueOccurrenceId(Identity, cause),
            CompositionIssueSeverity.Error,
            [new CompositionIssueReference(cause, CompositionIssueSeverity.Error, new CompositionIssueGeneralDetail(issue),
                [new CompositionIssueLocation(mappingId: "a"), new CompositionIssueLocation(mappingId: "b"),
                    new CompositionIssueLocation(slotId: "input-slot")])], new CompositionIssueMappingTarget("a"))];
        Assert.Equivalent(expected, snapshot.Occurrences, strict: true);
        Assert.False(admission.IsAdmitted);
        Assert.Equal(new ByteRange(0x20, 4), issue.Intersection);
    }

    /// <summary>All active global diagnostics stay visible, while another workflow's scoped warning stays out.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(ExperienceIds.AbMerge)]
    public void SystemDiagnosticsPreserveSeverityAndWorkflowScope(string? blockingWorkflowId)
    {
        ActionableSystemDiagnostic blocking = new("system.blocked", SystemDiagnosticCategory.CapabilityCatalog,
            SystemDiagnosticSeverity.Blocking, "Blocked.", "Reload.")
        {
            WorkflowId = blockingWorkflowId,
        };
        ActionableSystemDiagnostic warning = new("system.warning", SystemDiagnosticCategory.CapabilityCatalog,
            SystemDiagnosticSeverity.Warning, "Retained.", "Review.")
        {
            WorkflowId = Identity.WorkflowId,
        };
        ActionableSystemDiagnostic other = warning with { Code = "system.other", WorkflowId = ExperienceIds.AbMerge };
        SystemInformationSnapshot system = new(1, DateTimeOffset.UnixEpoch, "synthetic", new SystemRuntimeFacts("test", "test", "test"),
            CanonicalSupportMatrixCatalogState.Current, null, null, null, Token.Value, [],
            new ExternalProcessorEnvironmentStatus(ExternalProcessorEnvironmentState.Current, 1, 1, 0, []), [other, warning, blocking]);
        CompositionIssueCauseRef blockedCause = new(CompositionIssueSource.SystemDiagnostic, blocking.Code, "CapabilityCatalog");
        CompositionIssueCauseRef warningCause = new(CompositionIssueSource.SystemDiagnostic, warning.Code, "CapabilityCatalog");

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [], systemInformation: system);

        CompositionIssueOccurrence[] expected = [
            new CompositionIssueOccurrence(new CompositionIssueOccurrenceId(Identity, blockedCause), CompositionIssueSeverity.Error,
                [new CompositionIssueReference(blockedCause, CompositionIssueSeverity.Error, new CompositionIssueSystemDetail(blocking), [])], null),
            new CompositionIssueOccurrence(new CompositionIssueOccurrenceId(Identity, warningCause), CompositionIssueSeverity.Warning,
                [new CompositionIssueReference(warningCause, CompositionIssueSeverity.Warning, new CompositionIssueSystemDetail(warning), [])], null)];
        Assert.Equivalent(expected, snapshot.Occurrences, strict: true);
        Assert.True(system.IsBuildBlocked);
    }

    /// <summary>Two anomalies at different source locations retain separate identities within one severity group.</summary>
    [Fact]
    public void TpSvnAnomalyUsesOnlyOwnerSeverityAndSourceCoordinates()
    {
        TpSvnObservation first = new("tp-svn", new FirmwareAddressedRange("bank-a", new ByteRange(0x24, 4)), [0, 0, 0, 0]);
        TpSvnObservation second = new("tp-svn", new FirmwareAddressedRange("bank-b", new ByteRange(0x24, 4)), [0, 0, 0, 0]);
        TpSvnObservation normal = new("tp-svn", new FirmwareAddressedRange("bank-c", new ByteRange(0x24, 4)), [0xC0, 0x12, 0x34, 0x56]);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [],
            tpSvn: [new(Identity, "base", first), new(Identity, "base", second), new(Identity, "base", normal)]);

        CompositionIssueLocation firstLocation = new("bank-a", "base", sourceRange: new ByteRange(0x24, 4));
        CompositionIssueLocation secondLocation = new("bank-b", "base", sourceRange: new ByteRange(0x24, 4));
        CompositionIssueCauseRef firstCause = new(CompositionIssueSource.TpSvn, "metadata.tp-svn.not-stamped", "base", "NotStamped", firstLocation);
        CompositionIssueCauseRef secondCause = firstCause with { Location = secondLocation };
        Assert.Equal([new CompositionIssueOccurrenceId(Identity, firstCause), new CompositionIssueOccurrenceId(Identity, secondCause)],
            snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId));
        Assert.Equal([firstLocation, secondLocation], snapshot.Occurrences.SelectMany(static occurrence => occurrence.Locations));
        Assert.Equal([CompositionIssueSeverity.Warning, CompositionIssueSeverity.Warning], snapshot.Occurrences.Select(static occurrence => occurrence.Severity));
        Assert.Equal(new CompositionIssueGroupKey("metadata.tp-svn.not-stamped", CompositionIssueSeverity.Warning, "NotStamped"), Assert.Single(snapshot.Groups).Key);
        Assert.Equal(snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId), Assert.Single(snapshot.Groups).Members);
        Assert.Same(first, Assert.IsType<CompositionIssueTpSvnDetail>(Assert.Single(snapshot.Occurrences[0].Details)).Observation);
        Assert.Equal<byte>([0, 0, 0, 0], first.RawBytes.ToArray());
    }

    /// <summary>Group identity includes severity and cause variant in addition to the issue code.</summary>
    [Fact]
    public void SameCodeWithDifferentSeverityOrVariantStaysInSeparateGroups()
    {
        CompositionIssue error = new("same.code", "Error.");
        CompositionIssue warning = new("same.code", "Warning.", severity: CompositionIssueSeverity.Warning);
        CompositionIssue otherVariant = new("same.code", "Different cause.", severity: CompositionIssueSeverity.Warning);
        CompositionOutputNamePreview naming = new("test.bin", null, [error, warning, otherVariant],
            [new(error, new(CompositionIssueSource.OutputNaming, error.Code, "a", "first"), "a"),
                new(warning, new(CompositionIssueSource.OutputNaming, warning.Code, "b", "first"), "b"),
                new(otherVariant, new(CompositionIssueSource.OutputNaming, otherVariant.Code, "c", "second"), "c")]);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(Identity, new(Identity, Availability()), [], naming: new(Identity, naming));

        Assert.Equal([new CompositionIssueGroupKey("same.code", CompositionIssueSeverity.Error, "first"),
            new CompositionIssueGroupKey("same.code", CompositionIssueSeverity.Warning, "first"),
            new CompositionIssueGroupKey("same.code", CompositionIssueSeverity.Warning, "second")], snapshot.Groups.Select(static group => group.Key));
        Assert.Equal(snapshot.Occurrences.Select(static occurrence => occurrence.OccurrenceId), snapshot.Groups.SelectMany(static group => group.Members));
    }
}
