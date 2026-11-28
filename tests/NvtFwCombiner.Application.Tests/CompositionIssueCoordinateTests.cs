// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests;

/// <summary>Issue navigation joins published facts without changing occurrence identity or classification.</summary>
[Collection(nameof(MemoryLayoutProjectorSerialGroup))]
public sealed class CompositionIssueCoordinateTests
{
    /// <summary>A bank-local TP SVN range cannot become an output relation even when its numbers overlap one.</summary>
    [Fact]
    public void BankLocalTpSvnDoesNotLocateAnOutputWrite()
    {
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout();
        TpSvnObservation observation = new("tp-svn", new FirmwareAddressedRange("dp-input", new ByteRange(0, 4)), [0, 0, 0, 0]);
        CompositionIssueLocation location = new("dp-input", "dp-input", sourceRange: new ByteRange(0, 4), regionId: "b-bank");
        CompositionIssueCauseRef cause = new(CompositionIssueSource.TpSvn, "metadata.tp-svn.not-stamped", "dp-input", "NotStamped", location);

        CompositionIssueSnapshot actual = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [],
            tpSvn: [new CompositionIssueTpSvnInput(identity, "dp-input", observation, "b-bank")], memoryLayout: layout);

        CompositionIssueOccurrence[] expected = [new(new CompositionIssueOccurrenceId(identity, cause), CompositionIssueSeverity.Warning,
            [new CompositionIssueReference(cause, CompositionIssueSeverity.Warning, new CompositionIssueTpSvnDetail(observation), [location])],
            new CompositionIssueSlotTarget("dp-input"))];
        Assert.Equivalent(new CompositionIssueSnapshot(identity, expected, []), actual, strict: true);
        Assert.Equal([location], Assert.Single(actual.Occurrences).Locations);
        Assert.NotEmpty(layout.OutputWrites.Values);
    }

    /// <summary>Only the exact source space and slot can link an issue to an output relation.</summary>
    [Theory]
    [InlineData("dp-input", "dp-input", true)]
    [InlineData("tp-input", "dp-input", false)]
    [InlineData("dp-input", "tp-input", false)]
    public void SourceIssueJoinsOnlyItsPublishedSpaceAndSlot(string spaceId, string slotId, bool matches)
    {
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout();
        CompositionIssueLocation source = new(spaceId, slotId, sourceRange: new ByteRange(2, 1));
        CompositionIssue issue = new("naming.warning", "Owner text.", severity: CompositionIssueSeverity.Warning);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.OutputNaming, issue.Code, "token");
        CompositionOutputNamePreview naming = new("kept.bin", null, [issue], [new(issue, cause, "token", source)]);

        CompositionIssueSnapshot actual = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [], naming: new(identity, naming), memoryLayout: layout);

        CompositionIssueLocation[] locations = matches
            ? [source, new(outputWriteKey: layout.OutputWrites.Values[0].Key)] : [source];
        CompositionIssueOccurrence[] expected = [new(new(identity, cause), CompositionIssueSeverity.Warning,
            [new CompositionIssueReference(cause, CompositionIssueSeverity.Warning, new CompositionIssueNamingDetail(issue), locations)],
            new CompositionIssueSlotTarget(slotId))];
        Assert.Equivalent(expected, actual.Occurrences, strict: true);
        Assert.Equal([new CompositionIssueOccurrenceId(identity, cause)], Assert.Single(actual.Groups).Members);
        Assert.Empty(actual.PendingReasons);
        Assert.Equal("kept.bin", naming.FileName);
    }

    /// <summary>A stated operation identity excludes other writes even when the issue range overlaps both source slices.</summary>
    [Fact]
    public void OperationSourceRangeJoinsOnlyWritesOfItsOperation()
    {
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", Capacity, 0), MergePlan().AddressSpaces,
            [CompositionOperation.CopyRange("first", 10, "dp-input", new ByteRange(0, 2), "output-image", new ByteRange(0, 2),
                OverlapPolicy.Reject, "First source slice."),
             CompositionOperation.CopyRange("second", 20, "dp-input", new ByteRange(4, 2), "output-image", new ByteRange(8, 2),
                OverlapPolicy.Reject, "Second source slice.")]);
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout(plan);
        CompositionIssueLocation source = new("dp-input", "dp-input", operationId: "first", sourceRange: new ByteRange(0, 6));

        CompositionIssueOccurrence occurrence = Assert.Single(Project(identity, layout, source).Occurrences);

        CompositionIssueLocation[] expected = [source,
            new(outputWriteKey: new("first", new("flash", new ByteRange(0, 2)), new("dp-input", new ByteRange(0, 2))))];
        Assert.Equal(expected, Assert.Single(occurrence.References).Locations);
        Assert.Equal(expected, occurrence.Locations);
    }

    /// <summary>Each detail retains only the write key matched by its own source range.</summary>
    [Fact]
    public void ReferencesAtDifferentSourceRangesKeepOnlyTheirOwnWriteKeys()
    {
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", Capacity, 0), MergePlan().AddressSpaces,
            [CompositionOperation.CopyRange("first", 10, "dp-input", new ByteRange(0, 2), "output-image", new ByteRange(0, 2),
                OverlapPolicy.Reject, "First source slice."),
             CompositionOperation.CopyRange("second", 20, "dp-input", new ByteRange(4, 2), "output-image", new ByteRange(8, 2),
                OverlapPolicy.Reject, "Second source slice.")]);
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout(plan);
        CompositionIssueLocation firstSource = new("dp-input", "dp-input", sourceRange: new ByteRange(0, 2));
        CompositionIssueLocation secondSource = new("dp-input", "dp-input", sourceRange: new ByteRange(4, 2));
        CompositionIssue firstIssue = new("input.advisory", "First detail.", severity: CompositionIssueSeverity.Warning);
        CompositionIssue secondIssue = new("input.advisory", "Second detail.", severity: CompositionIssueSeverity.Warning);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.Input, firstIssue.Code, "dp-input");
        CompositionOutputNamePreview naming = new("kept.bin", null, [firstIssue, secondIssue],
            [new(firstIssue, cause, "first-token", firstSource), new(secondIssue, cause, "second-token", secondSource)]);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [],
            naming: new(identity, naming), memoryLayout: layout);

        CompositionIssueCauseRef firstReference = new(CompositionIssueSource.OutputNaming, firstIssue.Code, "first-token");
        CompositionIssueCauseRef secondReference = new(CompositionIssueSource.OutputNaming, secondIssue.Code, "second-token");
        CompositionIssueLocation[] firstLocations = [firstSource,
            new(outputWriteKey: new("first", new("flash", new ByteRange(0, 2)), new("dp-input", new ByteRange(0, 2))))];
        CompositionIssueLocation[] secondLocations = [secondSource,
            new(outputWriteKey: new("second", new("flash", new ByteRange(8, 2)), new("dp-input", new ByteRange(4, 2))))];
        CompositionIssueOccurrence expected = new(new(identity, cause), CompositionIssueSeverity.Warning,
            [new CompositionIssueReference(firstReference, CompositionIssueSeverity.Warning, new CompositionIssueNamingDetail(firstIssue), firstLocations),
             new CompositionIssueReference(secondReference, CompositionIssueSeverity.Warning, new CompositionIssueNamingDetail(secondIssue), secondLocations)],
            new CompositionIssueSlotTarget("dp-input"));
        CompositionIssueOccurrence actual = Assert.Single(snapshot.Occurrences);
        Assert.Equivalent(expected, actual, strict: true);
        Assert.Equal([firstReference, secondReference], actual.References.Select(static reference => reference.Cause));
        Assert.Equal(firstLocations, actual.References[0].Locations);
        Assert.Equal(secondLocations, actual.References[1].Locations);
        Assert.Equal([expected.OccurrenceId], Assert.Single(snapshot.Groups).Members);
        Assert.Empty(snapshot.PendingReasons);
    }

    /// <summary>All reported locations retain their original coordinate kind and unclamped range.</summary>
    [Theory]
    [InlineData(0, 2, true)]
    [InlineData(15, 2, false)]
    public void OutputIssueOutsideOutputRemainsDeclaredWithoutAnInventedWriteKey(long start, long length, bool matches)
    {
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout();
        CompositionIssueLocation output = new("flash", outputRange: new ByteRange(start, length));

        CompositionIssueOccurrence occurrence = Assert.Single(Project(identity, layout, output).Occurrences);

        CompositionIssueLocation[] expected = matches
            ? [output, new(outputWriteKey: layout.OutputWrites.Values[0].Key)] : [output];
        Assert.Equal(expected, occurrence.Locations);
        Assert.Null(occurrence.Locations[0].SourceRange);
        Assert.Equal(new ByteRange(start, length), occurrence.Locations[0].OutputRange);
    }

    /// <summary>An output range spanning two bank writes is not contained in either complete write.</summary>
    [Fact]
    public void OutputRangeSpanningBankWritesDoesNotAcquireAWriteKey()
    {
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", Capacity, 0), MergePlan().AddressSpaces,
            [CompositionOperation.CopyRange("copy-pair", 10, "dp-input", new ByteRange(0, Capacity),
                "output-image", new ByteRange(0, Capacity), OverlapPolicy.Reject, "Copy across two banks.")]);
        MemoryLayoutOutputWrite[] bankWrites = [
            new("copy-pair", new("flash", new ByteRange(0, 8)), "dp-input", "dp-input", new ByteRange(0, 8), "a"),
            new("copy-pair", new("flash", new ByteRange(8, 8)), "dp-input", "dp-input", new ByteRange(8, 8), "b")];
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout(plan, outputWrites: bankWrites);
        CompositionIssueLocation output = new("flash", outputRange: new ByteRange(7, 2));

        CompositionIssueOccurrence occurrence = Assert.Single(Project(identity, layout, output).Occurrences);

        CompositionIssueLocation[] expected = [output];
        Assert.Equal(expected, Assert.Single(occurrence.References).Locations);
        Assert.Equal(expected, occurrence.Locations);
    }

    /// <summary>One operation copied to two output positions retains two distinct navigation keys.</summary>
    [Fact]
    public void ReplicatedSourceRetainsEveryOutputKeyWithoutDuplicatingTheOccurrence()
    {
        CompositionPlan plan = new(
            [ImageInitialization.Blank("output-image", Capacity, 0), ImageInitialization.Blank("scratch", 8, 0)],
            "output-image", [.. MergePlan().AddressSpaces, new AddressSpace("scratch", 8, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("content", 10, "dp-input", new ByteRange(2, 2), "scratch", new ByteRange(0, 2),
                OverlapPolicy.Reject, "Content."),
             CompositionOperation.CopyRange("first", 20, "scratch", new ByteRange(0, 2), "output-image", new ByteRange(0, 2),
                OverlapPolicy.Reject, "First placement."),
             CompositionOperation.CopyRange("second", 30, "scratch", new ByteRange(0, 2), "output-image", new ByteRange(12, 2),
                OverlapPolicy.Reject, "Second placement.")]);
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout(plan);
        CompositionIssueLocation source = new("dp-input", "dp-input", sourceRange: new ByteRange(2, 2));

        CompositionIssueSnapshot snapshot = Project(identity, layout, source);

        CompositionIssueLocation[] expected = [source,
            new(outputWriteKey: new("content", new("flash", new ByteRange(0, 2)), new("dp-input", new ByteRange(2, 2)))),
            new(outputWriteKey: new("content", new("flash", new ByteRange(12, 2)), new("dp-input", new ByteRange(2, 2))))];
        Assert.Equal(expected, Assert.Single(snapshot.Occurrences).Locations);
        _ = Assert.Single(Assert.Single(snapshot.Groups).Members);
    }

    /// <summary>No owner location means details only, even when the layout contains matching-looking writes.</summary>
    [Fact]
    public void IssueWithNoLocationKeepsEmptyLocationsAndNoTarget()
    {
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout();
        CompositionIssue issue = new("name.warning", "dp-input flash copy-dp", severity: CompositionIssueSeverity.Warning);
        CompositionOutputNamePreview naming = new("kept.bin", null, [issue]);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [], naming: new(identity, naming), memoryLayout: layout);

        CompositionIssueCauseRef cause = new(CompositionIssueSource.OutputNaming, issue.Code, string.Empty);
        CompositionIssueOccurrence[] expected = [new(new(identity, cause), CompositionIssueSeverity.Warning,
            [new CompositionIssueReference(cause, CompositionIssueSeverity.Warning, new CompositionIssueNamingDetail(issue), [])], null)];
        Assert.Equivalent(expected, snapshot.Occurrences, strict: true);
    }

    /// <summary>Settings issues use typed token keys and do not acquire made-up byte locations.</summary>
    [Fact]
    public void NamingTokenWithoutByteLocationPublishesTypedSettingsTarget()
    {
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout();

        CompositionIssueOccurrence occurrence = Assert.Single(Project(identity, layout, null).Occurrences);

        Assert.Equal(new CompositionIssueOutputNameTokenTarget("token"), occurrence.NavigationTarget);
        _ = Assert.IsType<CompositionIssueSettingsTarget>(occurrence.NavigationTarget, exactMatch: false);
        Assert.Empty(occurrence.Locations);
    }

    /// <summary>An existing General row key is a settings target even when no mapping range is available.</summary>
    [Fact]
    public void GeneralMappingIssueKeepsTypedSettingsRowAndOriginalBlockingResult()
    {
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout();
        GeneralAuthoringAdmissionIssue issue = new("general.invalid", "invalid", "Owner detail.", ["row"]);
        GeneralAuthoringAdmissionResult admission = new(new GeneralMappingDraftState([]), "parent", null, null, [], [], [issue]);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [],
            generalAdmission: new(identity, admission), memoryLayout: layout);

        CompositionIssueCauseRef cause = new(CompositionIssueSource.GeneralAdmission, issue.Code, issue.IssueId);
        CompositionIssueOccurrence[] expected = [new(new(identity, cause), CompositionIssueSeverity.Error,
            [new CompositionIssueReference(cause, CompositionIssueSeverity.Error, new CompositionIssueGeneralDetail(issue),
                [new CompositionIssueLocation(mappingId: "row")])], new CompositionIssueMappingTarget("row"))];
        Assert.Equivalent(expected, snapshot.Occurrences, strict: true);
        _ = Assert.IsType<CompositionIssueSettingsTarget>(Assert.Single(snapshot.Occurrences).NavigationTarget, exactMatch: false);
        Assert.False(admission.IsAdmitted);
    }

    /// <summary>A locator can carry an exact write key, while a dangling key is rejected rather than redirected.</summary>
    [Fact]
    public void ExplicitWriteKeyReferencesThePublishedLayout()
    {
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout();
        CompositionIssueLocation location = new(outputWriteKey: layout.OutputWrites.Values[0].Key);

        CompositionIssueOccurrence occurrence = Assert.Single(Project(identity, layout, location).Occurrences);

        Assert.Equal([location], occurrence.Locations);
        Assert.Equal([location], Assert.Single(occurrence.References).Locations);
    }

    /// <summary>A foreign write key never redirects to the same-looking output range.</summary>
    [Fact]
    public void DanglingWriteKeyIsRejected()
    {
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout();
        CompositionIssueLocation location = new(outputWriteKey: new("foreign", new("flash", new ByteRange(0, 4))));

        _ = Assert.Throws<ArgumentException>(() => Project(identity, layout, location));
    }

    /// <summary>An operation identity can reference a declared placement only when the overlay is available.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OperationLocationDoesNotInventCoordinatesWithoutACompiledOverlay(bool withOverlay)
    {
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout(withOverlay: withOverlay);
        CompositionIssueLocation operation = new(operationId: "copy-dp");

        CompositionIssueOccurrence occurrence = Assert.Single(Project(identity, layout, operation).Occurrences);

        CompositionIssueLocation[] expected = withOverlay
            ? [operation, new(outputWriteKey: new("copy-dp", new("flash", new ByteRange(0, 4)), new("dp-input", new ByteRange(0, 4))))] : [operation];
        Assert.Equal(expected, occurrence.Locations);
    }

    /// <summary>A range-less operation locator filters shared-operation write facts by every stated source identity.</summary>
    [Theory]
    [InlineData(null, "tp-a", true)]
    [InlineData("tp-a-source", null, true)]
    [InlineData("tp-a-source", "tp-a", true)]
    [InlineData("tp-b-source", "tp-a", false)]
    [InlineData("tp-a-source", "tp-b", false)]
    [InlineData("missing-space", "tp-a", false)]
    [InlineData("tp-a-source", "missing-slot", false)]
    public void OperationLocationWithoutRangeRespectsEveryStatedSourceIdentity(string? spaceId, string? slotId, bool matches)
    {
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", Capacity, 0), MergePlan().AddressSpaces,
            [CompositionOperation.CopyRange("copy-pair", 10, "dp-input", new ByteRange(0, Capacity),
                "output-image", new ByteRange(0, Capacity), OverlapPolicy.Reject, "Synthetic shared-operation placement.")]);
        MemoryLayoutOutputWrite first = new("copy-pair", new("flash", new ByteRange(0, 2)),
            "tp-a", "tp-a-source", new ByteRange(1, 2), null);
        MemoryLayoutOutputWrite second = new("copy-pair", new("flash", new ByteRange(8, 2)),
            "tp-b", "tp-b-source", new ByteRange(4, 2), null);
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout(plan, outputWrites: [first, second]);
        CompositionIssueLocation location = new(spaceId, slotId, operationId: "copy-pair");

        CompositionIssueOccurrence occurrence = Assert.Single(Project(identity, layout, location).Occurrences);

        CompositionIssueLocation[] expected = matches ? [location, new(outputWriteKey: first.Key)] : [location];
        Assert.Equal(expected, Assert.Single(occurrence.References).Locations);
        Assert.Equal(expected, occurrence.Locations);
    }

    /// <summary>A range-less output-space locator cannot match a fill write's absent source space.</summary>
    [Fact]
    public void OperationLocationWithoutRangeDoesNotMatchFillOutputSpace()
    {
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", Capacity, 0), MergePlan().AddressSpaces,
            [CompositionOperation.FillRange("fill", 10, "output-image", new ByteRange(0, 4), 0xA5,
                OverlapPolicy.Reject, "Source-less fill.")]);
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout(plan);
        CompositionIssueLocation location = new("flash", operationId: "fill");

        CompositionIssueOccurrence occurrence = Assert.Single(Project(identity, layout, location).Occurrences);

        MemoryLayoutOutputWrite[] expectedWrites = [new("fill", new("flash", new ByteRange(0, 4)), null, null, null, null)];
        CompositionIssueLocation[] expected = [location];
        Assert.Equal(expectedWrites, layout.OutputWrites.Values);
        Assert.Equal(expected, Assert.Single(occurrence.References).Locations);
        Assert.Equal(expected, occurrence.Locations);
    }

    /// <summary>Adding layout navigation must preserve the original reference's location order and multiplicity.</summary>
    [Fact]
    public void LayoutJoinPreservesDuplicateOriginalLocationsInOrder()
    {
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout();
        GeneralAuthoringAdmissionIssue issue = new("general.invalid", "invalid", "Owner detail.", ["first", "row", "row"]);
        GeneralAuthoringAdmissionResult admission = new(new GeneralMappingDraftState([]), "parent", null, null, [], [], [issue]);
        CompositionIssueSnapshot original = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [], generalAdmission: new(identity, admission));

        CompositionIssueSnapshot actual = CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [],
            generalAdmission: new(identity, admission), memoryLayout: layout);

        CompositionIssueLocation[] expected = [new(mappingId: "first"), new(mappingId: "row"), new(mappingId: "row")];
        Assert.Equal(expected, Assert.Single(Assert.Single(original.Occurrences).References).Locations);
        Assert.Equal(expected, Assert.Single(Assert.Single(actual.Occurrences).References).Locations);
        Assert.Equivalent(original, actual, strict: true);
    }

    /// <summary>Different source slices written to the same output placement retain distinct relation keys.</summary>
    [Fact]
    public void ReusedOutputPlacementDoesNotCollapseDistinctSourceRelations()
    {
        CompositionPlan plan = new(
            [ImageInitialization.Blank("output-image", Capacity, 0), ImageInitialization.Blank("scratch", 8, 0)],
            "output-image", [.. MergePlan().AddressSpaces, new AddressSpace("scratch", 8, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("content", 10, "dp-input", new ByteRange(2, 4), "scratch", new ByteRange(0, 4),
                OverlapPolicy.Reject, "Content."),
             CompositionOperation.CopyRange("first", 20, "scratch", new ByteRange(0, 2), "output-image", new ByteRange(0, 2),
                OverlapPolicy.Reject, "First source slice."),
             CompositionOperation.CopyRange("second", 30, "scratch", new ByteRange(2, 2), "output-image", new ByteRange(0, 2),
                OverlapPolicy.ReplaceExisting, "Second source slice at the same placement.")]);
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout(plan);
        CompositionIssueLocation source = new("dp-input", "dp-input", sourceRange: new ByteRange(2, 4));

        CompositionIssueOccurrence occurrence = Assert.Single(Project(identity, layout, source).Occurrences);

        CompositionIssueLocation[] expected = [source,
            new(outputWriteKey: new("content", new("flash", new ByteRange(0, 2)), new("dp-input", new ByteRange(2, 2)))),
            new(outputWriteKey: new("content", new("flash", new ByteRange(0, 2)), new("dp-input", new ByteRange(4, 2))))];
        Assert.Equal(expected, occurrence.Locations);
        Assert.Equal(2, layout.OutputWrites.Values.Count);
    }

    /// <summary>Coordinates from another publication, route or revision cannot leak into the issue snapshot.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void StaleLayoutIdentityIsRejected(int changedField)
    {
        (MemoryLayoutSnapshot layout, CompositionIssueSnapshotIdentity identity) = Layout();
        CompositionIssueSnapshotIdentity stale = changedField switch
        {
            0 => identity with { RouteId = "other-route" },
            1 => identity with { Publication = new ResolutionToken("other-publication") },
            2 => identity with { Revision = new AuthoringRevision(4) },
            _ => identity with { WorkflowId = ExperienceIds.AbMerge },
        };

        _ = Assert.Throws<ArgumentException>(() => Project(stale, layout, null));
    }

    private static CapabilityActionAvailability Availability()
    {
        return new CapabilityActionAvailability([]);
    }

    private static CompositionIssueSnapshot Project(CompositionIssueSnapshotIdentity identity, MemoryLayoutSnapshot layout,
        CompositionIssueLocation? location)
    {
        CompositionIssue issue = new("naming.warning", "Owner detail.", severity: CompositionIssueSeverity.Warning);
        CompositionIssueCauseRef cause = new(CompositionIssueSource.OutputNaming, issue.Code, "token");
        CompositionOutputNamePreview naming = new("kept.bin", null, [issue], [new(issue, cause, "token", location)]);
        return CompositionIssueSnapshotProjector.Project(identity, new(identity, Availability()), [], naming: new(identity, naming), memoryLayout: layout);
    }

    private static (MemoryLayoutSnapshot Layout, CompositionIssueSnapshotIdentity Identity) Layout(
        CompositionPlan? plan = null, bool withOverlay = true, IReadOnlyList<MemoryLayoutOutputWrite>? outputWrites = null)
    {
        ProjectionFixture fixture = CreateFixture(CompositionKind.Merge, plan);
        ActiveSessionSnapshot session = CreateSession(fixture, Slot("dp-input", AuthoringSlotLifecycle.Verified, Capacity),
            Slot("tp-input", AuthoringSlotLifecycle.Verified, Capacity));
        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(fixture.Capability, session, withOverlay ? fixture.Composition : null);
        if (outputWrites is not null)
        {
            // Synthetic published facts isolate the issue/layout join contract from the coordinate producer.
            layout = new MemoryLayoutSnapshot(fixture.Capability, session, fixture.ResolvedMap.ImageMap,
                layout.Capacity, layout.BeforeSegments, layout.AfterSegments, layout.PendingItems, layout.SectionLocators, layout.Banks,
                new MemoryLayoutProjectedFacts(layout.ReadOnlyRanges, layout.DpVersionLocations, layout.Steps,
                    MemoryLayoutFactSet<MemoryLayoutOutputWrite>.Known(outputWrites)));
        }
        return (layout, new CompositionIssueSnapshotIdentity(session.WorkflowId, session.SelectedRouteId,
            session.AuthoringRevision, session.ResolutionToken, CompositionIssueStage.Authoring));
    }
}
