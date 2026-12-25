// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.MemoryLayout;

/// <summary>Complete declared source/output relations, independent of rendered map geometry.</summary>
[Collection(nameof(MemoryLayoutProjectorSerialGroup))]
public sealed class MemoryLayoutSourceCoordinateTests
{
    /// <summary>The plan output space and canonical map space need not have the same name.</summary>
    [Fact]
    public void StandardMergeRetainsBothAddressSpacesAndEveryWriteField()
    {
        ProjectionFixture fixture = CreateFixture(CompositionKind.Merge);
        ActiveSessionSnapshot session = CreateSession(fixture,
            Slot("dp-input", AuthoringSlotLifecycle.Verified, Capacity), Slot("tp-input", AuthoringSlotLifecycle.Verified, Capacity));

        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(fixture.Capability, session, fixture.Composition);

        MemoryLayoutOutputWrite[] expected = [
            new("copy-dp", new("flash", new ByteRange(0, 4)), "dp-input", "dp-input", new ByteRange(0, 4), null),
            new("copy-tp", new("flash", new ByteRange(12, 4)), "tp-input", "tp-input", new ByteRange(12, 4), null)];
        Assert.Equal(expected, layout.OutputWrites.Values);
        Assert.Equal(new FirmwareAddressedRange("tp-input", new ByteRange(12, 4)), layout.OutputWrites.Values[1].SourceCoordinates);
        Assert.Equal(new MemoryLayoutOutputWriteKey("copy-tp", new("flash", new ByteRange(12, 4)), new("tp-input", new ByteRange(12, 4))),
            layout.OutputWrites.Values[1].Key);
        Assert.Equal(fixture.Composition.Plan.OrderedOperations, layout.Steps.Values);
    }

    /// <summary>General's per-binding authoring key is a mapping row, not the source address space.</summary>
    [Fact]
    public void GeneralMergeRetainsMappingSlotAndDifferentInputAndOutputSpaces()
    {
        CompiledComposition composition = CreateLogicalGeneralMergeComposition();
        ResolvedCapability capability = CreateLogicalGeneralMergeCapability(composition);
        CapabilityRouteIdentity route = capability.Identity;
        GeneralMappingDraftState draft = new([
            new("copy-a", ExplicitMappingOperationKind.CopyRange, GeneralMappingSource.File("a.bin"), new ByteRange(0, 2),
                "output-image", new ByteRange(0, 2), OverlapPolicy.Reject, 1, "First mapping."),
            new("copy-b", ExplicitMappingOperationKind.CopyRange, GeneralMappingSource.File("b.bin"), new ByteRange(0, 2),
                "output-image", new ByteRange(4, 2), OverlapPolicy.Reject, 1, "Second mapping.")]);
        ActiveSessionSnapshot session = new(route.WorkflowId,
            new(route.RouteId, capability.CapabilityFingerprint, null, Token, new AuthoringRevision(3)),
            true, route.IcId, route.IcCountVariant, route.MapVariant,
            [route.IcId], [route.IcCountVariant],
            [Slot("copy-a", AuthoringSlotLifecycle.Verified, 2), Slot("copy-b", AuthoringSlotLifecycle.Verified, 2)],
            new GeneralMergeDraftState(new GeneralMergeOutputInitializer(6), draft), capability.CapabilityFingerprint, []);

        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(capability, session, capability.CompiledComposition);

        MemoryLayoutOutputWrite[] expected = [
            new("copy-a", new("output-image", new ByteRange(0, 2)), "copy-a", "source-a", new ByteRange(0, 2), null),
            new("copy-b", new("output-image", new ByteRange(4, 2)), "copy-b", "source-b", new ByteRange(0, 2), null)];
        Assert.Equal(expected, layout.OutputWrites.Values);
        Assert.Equal(MemoryLayoutGeometryKind.LogicalOutput, layout.GeometryKind);
    }

    /// <summary>A declared bank boundary splits both sides of a relation, preserving clone source coordinates.</summary>
    [Fact]
    public void BankBoundarySplitsCloneSourceAndOutputWithoutUsingWorkspaceAsInputSpace()
    {
        CompositionPlan plan = new(
            [ImageInitialization.Blank("output-image", Capacity, 0), ImageInitialization.Reference("scratch", "dp-input", Capacity)],
            "output-image", [.. MergePlan().AddressSpaces, new AddressSpace("scratch", Capacity, AddressSpaceMutability.Mutable)],
            [CompositionOperation.CopyRange("publish-clone", 10, "scratch", new ByteRange(2, 6), "output-image",
                new ByteRange(6, 6), OverlapPolicy.Reject, "Publish cloned input across two declared banks.")]);
        ProjectionFixture fixture = CreateFixture(CompositionKind.Merge, plan);
        MemoryLayoutBankLocator[] banks = [new("a", "flash", new ByteRange(0, 8)), new("b", "flash", new ByteRange(8, 8))];

        MemoryLayoutFactSet<MemoryLayoutOutputWrite> writes = MemoryLayoutOutputWriteProjection.Create(fixture.Composition,
            "flash", new Dictionary<string, string> { ["dp-input"] = "selected-dp" }, banks);

        MemoryLayoutOutputWrite[] expected = [
            new("publish-clone", new("flash", new ByteRange(6, 2)), "selected-dp", "dp-input", new ByteRange(2, 2), "a"),
            new("publish-clone", new("flash", new ByteRange(8, 4)), "selected-dp", "dp-input", new ByteRange(4, 4), "b")];
        Assert.Equal(MemoryLayoutFactStatus.KnownWithValues, writes.Status);
        Assert.Equal(expected, writes.Values);
        Assert.NotEqual(writes.Values[0].Key, writes.Values[1].Key);
    }

    /// <summary>CtrlRAM geometry comes from the canonical region while coordinates come from the same declared copy.</summary>
    [Fact]
    public void CtrlRamWriteRetainsCompactSourceAndCanonicalOutputCoordinates()
    {
        CompositionPlan original = ReplacePlan();
        CompositionPlan plan = new(original.Initializations, original.OutputSpaceId, original.AddressSpaces,
            [CompositionOperation.ReplaceRange("ctrlram", 10, "dp-replacement", new ByteRange(1, 2), "output-image",
                new ByteRange(13, 2), OverlapPolicy.Reject, "Synthetic compact CtrlRAM copy.")]);
        ProjectionFixture fixture = CreateFixture(CompositionKind.Replace, plan,
            customWorkflowId: ExperienceIds.CtrlRamReplace, ctrlRamMap: true);
        ActiveSessionSnapshot session = CreateSession(fixture, Slot("reference-base", AuthoringSlotLifecycle.Verified, Capacity),
            Slot("dp-replacement", AuthoringSlotLifecycle.Verified, Capacity));

        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(fixture.Capability, session, fixture.Composition);

        MemoryLayoutOutputWrite[] expected = [
            new("ctrlram", new("flash", new ByteRange(13, 2)), "dp-replacement", "dp-replacement", new ByteRange(1, 2), null)];
        Assert.Equal(expected, layout.OutputWrites.Values);
        Assert.Contains(layout.AfterSegments, static segment => segment.Range == new ByteRange(13, 2) &&
            segment.ContentRole == MemoryContentRole.CtrlRam);
    }

    /// <summary>The canonical plan rejects an out-of-output write before any layout can silently clamp it.</summary>
    [Fact]
    public void WriteBeyondOutputIsRejectedBeforeProjection()
    {
        CompositionPlan original = MergePlan();
        CompositionOperation outside = CompositionOperation.CopyRange("outside", 10, "dp-input", new ByteRange(0, 2),
            "output-image", new ByteRange(15, 2), OverlapPolicy.Reject, "Outside output.");

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new CompositionPlan(original.Initializations,
            original.OutputSpaceId, original.AddressSpaces, [outside]));
    }

    /// <summary>Each key field participates in identity; address spaces with equal offsets remain distinct.</summary>
    [Fact]
    public void WriteKeyEqualityIncludesOperationSpaceAndCompleteRange()
    {
        MemoryLayoutOutputWriteKey key = new("step", new("flash", new ByteRange(0, 4)));

        Assert.Equal(new MemoryLayoutOutputWriteKey("step", new("flash", new ByteRange(0, 4))), key);
        Assert.NotEqual(new MemoryLayoutOutputWriteKey("other", new("flash", new ByteRange(0, 4))), key);
        Assert.NotEqual(new MemoryLayoutOutputWriteKey("step", new("other", new ByteRange(0, 4))), key);
        Assert.NotEqual(new MemoryLayoutOutputWriteKey("step", new("flash", new ByteRange(1, 4))), key);
        Assert.NotEqual(new MemoryLayoutOutputWriteKey("step", new("flash", new ByteRange(0, 3))), key);
        Assert.NotEqual(new MemoryLayoutOutputWriteKey("step", new("flash", new ByteRange(0, 4)), new("input", new ByteRange(0, 4))), key);
        Assert.NotEqual(new MemoryLayoutOutputWriteKey("step", new("flash", new ByteRange(0, 4)), new("input", new ByteRange(0, 4))),
            new MemoryLayoutOutputWriteKey("step", new("flash", new ByteRange(0, 4)), new("input", new ByteRange(1, 4))));
        Assert.NotEqual(new MemoryLayoutOutputWriteKey("step", new("flash", new ByteRange(0, 4)), new("input", new ByteRange(0, 4))),
            new MemoryLayoutOutputWriteKey("step", new("flash", new ByteRange(0, 4)), new("other", new ByteRange(0, 4))));
    }

    /// <summary>A key cannot be created without an operation or addressed range.</summary>
    [Fact]
    public void WriteKeyRejectsMissingOperationAndOutput()
    {
        _ = Assert.Throws<ArgumentException>(() => new MemoryLayoutOutputWriteKey(" ", new("flash", new ByteRange(0, 4))));
        _ = Assert.Throws<ArgumentNullException>(() => new MemoryLayoutOutputWriteKey("step", null!));
    }
}
