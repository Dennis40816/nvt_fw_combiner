using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests;

public sealed partial class CompositionIssueSnapshotTests
{
    /// <summary>Real naming transport cannot add a covered slice back to the canonical short-input occurrence.</summary>
    [Fact]
    public async Task ShortInputNamingReferenceKeepsTheSameMissingTailRestriction()
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        byte[] bytes = [0x10, 0x20, 0x30];
        (CompiledInputArtifactInspectionResult _, AuthoringInputSlotStatus slot,
            CompositionIssueSnapshotIdentity identity) = InspectPrimaryFinding(capability, bytes);
        CompositionRunService service = new(new FakeArtifactReader(new Dictionary<string, byte[]>
        {
            ["short-artifact"] = bytes,
        }), new FakeClock([FirstTimestamp]));
        CompositionRunRequest request = new("short-input", capability.CompiledComposition,
            [new InputArtifactBinding(SourceSpace, SourceSlot, "short-artifact", "short.bin",
                capability.CompiledComposition.V2Details.InputContract.Slots.Single().ArtifactClass)], "synthetic-standard-merge.bin",
            resolvedCapability: capability);
        CompositionOutputNamePreview naming = await service.ResolveOutputNameAsync(request, TestContext.Current.CancellationToken);
        MemoryLayoutOutputWrite covered = new("copy-source", new("flash", new ByteRange(0, 3)),
            SourceSlot, SourceSpace, new ByteRange(0, 3), null);
        MemoryLayoutOutputWrite blocked = new("copy-source", new("flash", new ByteRange(4, 4)),
            SourceSlot, SourceSpace, new ByteRange(0, 4), null);
        MemoryLayoutSnapshot layout = CombinationLayout(capability, slot.AuthoringRevision, covered, blocked);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, Availability()), [slot], naming: new(identity, naming), memoryLayout: layout);

        CompositionIssueOccurrence occurrence = Assert.Single(snapshot.Occurrences);
        Assert.Equal(2, occurrence.References.Count);
        Assert.All(occurrence.References, reference => Assert.Equal([blocked.Key],
            reference.Locations.Select(location => location.OutputWriteKey).OfType<MemoryLayoutOutputWriteKey>()));
        Assert.Equal([blocked.Key], occurrence.Locations.Select(location => location.OutputWriteKey).OfType<MemoryLayoutOutputWriteKey>());
    }

    /// <summary>Missing tails join every complete placement while covered slices and other inputs stay unrelated.</summary>
    [Theory]
    [InlineData(ExperienceIds.StandardMerge)]
    [InlineData(ExperienceIds.AbMerge)]
    [InlineData(ExperienceIds.GeneralMerge)]
    [InlineData(ExperienceIds.CtrlRamReplace)]
    public void ShortInputJoinsOnlyWritesThatReadItsMissingTail(string workflow)
    {
        ResolvedCapability capability = CreateCapability(workflow);
        (CompiledInputArtifactInspectionResult _, AuthoringInputSlotStatus slot,
            CompositionIssueSnapshotIdentity identity) = InspectPrimaryFinding(capability, [0x10, 0x20, 0x30]);
        string sourceSlot = SourceSlotFor(workflow);
        MemoryLayoutOutputWrite[] writes = [
            new("copy-source", new("flash", new ByteRange(0, 3)), sourceSlot, SourceSpace, new ByteRange(0, 3), null),
            new("copy-source", new("flash", new ByteRange(8, 4)), sourceSlot, SourceSpace, new ByteRange(0, 4), null),
            new("copy-source", new("flash", new ByteRange(12, 2)), sourceSlot, SourceSpace, new ByteRange(2, 2), null),
            new("copy-source", new("flash", new ByteRange(16, 4)), "other-slot", SourceSpace, new ByteRange(0, 4), null),
            new("copy-source", new("flash", new ByteRange(20, 4)), sourceSlot, "other-space", new ByteRange(0, 4), null),
            new("initialize", new("flash", new ByteRange(24, 4)), null, null, null, null)];
        MemoryLayoutSnapshot layout = CombinationLayout(capability, slot.AuthoringRevision, writes);

        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, Availability()), [slot], memoryLayout: layout);

        CompositionIssueOccurrence issue = Assert.Single(snapshot.Occurrences);
        Assert.Equal([writes[1].Key, writes[2].Key], issue.Locations.Select(location => location.OutputWriteKey).OfType<MemoryLayoutOutputWriteKey>());
        Assert.Equal(new ByteRange(0, 4), issue.Locations[0].SourceRange);
        Assert.Null(issue.Locations[0].OperationId);
        Assert.Equal(CompositionIssueSeverity.Error, issue.Severity);
    }

    /// <summary>Missing proof does not invent an initializer or reuse another layout publication.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ShortInputWithoutDeclaredWritesHasNoOutputRelation(bool withLayout)
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.CtrlRamReplace);
        (CompiledInputArtifactInspectionResult _, AuthoringInputSlotStatus slot,
            CompositionIssueSnapshotIdentity identity) = InspectPrimaryFinding(capability, [0x10, 0x20, 0x30]);
        MemoryLayoutSnapshot? layout = withLayout ? CombinationLayout(capability, slot.AuthoringRevision) : null;
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, Availability()), [slot], memoryLayout: layout);
        Assert.All(snapshot.Occurrences.SelectMany(issue => issue.Locations), location =>
        {
            Assert.Null(location.OperationId);
            Assert.Null(location.OutputWriteKey);
            Assert.Null(location.OutputRange);
        });
        if (layout is not null)
        {
            _ = Assert.Throws<ArgumentException>(() => CompositionIssueSnapshotProjector.Project(
                identity with { Revision = new AuthoringRevision(identity.Revision.Value + 1) },
                new(identity, Availability()), [slot], memoryLayout: layout));
        }
    }

    /// <summary>Complete or overlong inputs and an unselected input never acquire missing-tail placements.</summary>
    [Theory]
    [InlineData(4)]
    [InlineData(6)]
    public void InputsWithoutMissingTailHaveNoBlockedOutput(int length)
    {
        ResolvedCapability capability = CreateCapability(ExperienceIds.StandardMerge);
        (CompiledInputArtifactInspectionResult _, AuthoringInputSlotStatus slot,
            CompositionIssueSnapshotIdentity identity) = InspectPrimaryFinding(capability, new byte[length]);
        MemoryLayoutSnapshot layout = CombinationLayout(capability, slot.AuthoringRevision,
            new MemoryLayoutOutputWrite("copy-source", new("flash", new ByteRange(8, 4)), SourceSlot, SourceSpace, new ByteRange(0, 4), null));
        CompositionIssueSnapshot snapshot = CompositionIssueSnapshotProjector.Project(identity,
            new(identity, Availability()), [slot], memoryLayout: layout);
        Assert.DoesNotContain(snapshot.Occurrences.SelectMany(issue => issue.Locations), location => location.OutputWriteKey is not null);
        Assert.Empty(CompositionIssueSnapshotProjector.Project(identity,
            new(identity, Availability()), [], memoryLayout: layout).Occurrences);
    }
}
