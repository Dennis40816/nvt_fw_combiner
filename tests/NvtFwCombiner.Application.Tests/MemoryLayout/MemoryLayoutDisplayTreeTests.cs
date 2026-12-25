using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Composition;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.MemoryLayout;

/// <summary>Checks display ownership, two-level tiling and published problem attribution.</summary>
public sealed class MemoryLayoutDisplayTreeTests
{
    /// <summary>Display ranges join touching fragments while preserving unoccupied gaps.</summary>
    [Fact]
    public void AdjacentCoverageRangesJoinWithoutAbsorbingGaps()
    {
        ByteRange[] ranges = [new(0, 4), new(4, 4), new(12, 4), new(16, 4)];

        Assert.Equal([new ByteRange(0, 8), new ByteRange(12, 8)], MemoryLayoutNode.Merge(ranges));
    }

    /// <summary>The node snapshots ranges, child identities and coverage before publication.</summary>
    [Fact]
    public void DisplayNodeOwnsItsPublishedCollections()
    {
        MemoryLayoutSnapshot layout = DeclaredLayout();
        List<ByteRange> ranges = [new(0, layout.Capacity)];
        List<MemoryLayoutSegment> coverage = [.. layout.AfterSegments];
        List<MemoryLayoutNode> children = [.. MemoryLayoutProjector.ProjectDisplayTree(layout)];
        MemoryLayoutNode[] expected = [.. children];
        var node = new MemoryLayoutNode("snapshot", MemoryLayoutNodeKind.Input, layout.AddressSpaceId,
            ranges, MemoryArtifactKind.Other, "source", null, null, coverage, children);
        ranges.Clear(); coverage.Clear(); children.Clear();
        Assert.Equal([new ByteRange(0, layout.Capacity)], node.Ranges);
        Assert.Equal(layout.AfterSegments, node.Coverage);
        Assert.Equal(expected, node.Children);
    }

    /// <summary>Loading only a reference does not fabricate a selected replacement root.</summary>
    [Theory]
    [InlineData(1, ReplaceRegionGroup.Base)]
    [InlineData(1, ReplaceRegionGroup.Common)]
    [InlineData(2, ReplaceRegionGroup.Base)]
    public void CtrlRamWithoutAReplacementHasNoFileRoots(int count, ReplaceRegionGroup group)
    {
        CompiledComposition composition = CreateRuntimeReferenceCandidate(rootOwner: FirmwareRegionOwner.Tp,
            rootKind: FirmwareRegionKind.CtrlRam, topologyRequirement: TopologyRequirement.RequireExactCount(count),
            requestedTopology: new(count, "selected", TopologySelectionSource.Requested, "count"));
        var route = new CapabilityRouteIdentity("NT-SYNTHETIC", ExperienceIds.CtrlRamReplace, "selected", "map");
        ResolvedCapability capability = Capability(route, composition);
        composition = capability.CompiledComposition;
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap map = composition.V2Details.Provenance.ResolvedMap;
        var fixture = new ProjectionFixture(route, capability, composition, map, map.ImageMap.Regions[0], map.ImageMap.Regions[0]);
        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(capability, CreateSession(fixture,
            Slot("reference-slot", AuthoringSlotLifecycle.Verified, 4), Slot("source-a", AuthoringSlotLifecycle.Empty)), composition,
            [new("annotation", "CtrlRAM", 0, 4, false, group, CtrlRamRegionRole.Normal)]);
        Assert.Equal(count, layout.ChipCount);
        Assert.Empty(MemoryLayoutProjector.ProjectDisplayTree(layout));
    }

    /// <summary>A replacement root contains only the selected file and excludes retained targets.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CtrlRamFileRootsExcludeReferenceDeclarations(bool multipleTargets)
    {
        FirmwareRegion[] regions =
        [
            Region("image", null, FirmwareRegionKind.Image, 0, 16),
            Region("dp-code", "image", FirmwareRegionKind.Code, 0, 8),
            Region("retained", "image", FirmwareRegionKind.CtrlRam, 8, 4),
            Region("tp-code", "image", FirmwareRegionKind.CtrlRam, 12, 4),
        ];
        CompositionPlan original = ReplacePlan();
        var operations = new List<CompositionOperation>
        {
            CompositionOperation.ReplaceRange("replace", 1, "dp-replacement", new(12, 4), "output-image", new(12, 4), OverlapPolicy.Reject, "replace"),
        };
        if (multipleTargets)
        {
            operations.Add(CompositionOperation.ReplaceRange("replace-other", 2, "dp-replacement", new(8, 4), "output-image", new(8, 4), OverlapPolicy.Reject, "replace other"));
        }
        CompositionPlan plan = new(original.OutputInitialization, original.AddressSpaces, operations);
        ProjectionFixture fixture = CreateFixture(CompositionKind.Replace, plan,
            customWorkflowId: ExperienceIds.CtrlRamReplace, customRegions: regions);
        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(fixture.Capability, CreateSession(fixture,
            Slot("reference-base", AuthoringSlotLifecycle.Verified, Capacity), Slot("dp-replacement", AuthoringSlotLifecycle.Verified, Capacity)),
            fixture.Composition, [new("first", "first", 8, 4, false, ReplaceRegionGroup.Master, CtrlRamRegionRole.Normal),
                new("second", "second", 12, 4, true, ReplaceRegionGroup.Master, CtrlRamRegionRole.Vn)]);
        IReadOnlyList<MemoryLayoutNode> roots = MemoryLayoutProjector.ProjectDisplayTree(layout);
        MemoryLayoutNode run = Assert.Single(roots);
        Assert.Equal(MemoryLayoutNodeKind.Input, run.Kind);
        Assert.Equal("dp-replacement", run.SourceSlotId);
        Assert.Equal(MemoryArtifactKind.DpReplacement, run.File);
        Assert.Equal([multipleTargets ? new ByteRange(8, 8) : new ByteRange(12, 4)], run.Ranges);
        Assert.Equal(multipleTargets ? "retained,tp-code" : "",
            string.Join(',', run.Children.Select(static child => child.Declaration!.RegionId)));
        AssertTreeTiles(layout, roots);
    }

    /// <summary>Declared bank locators annotate inputs and gaps without changing the first display level.</summary>
    [Fact]
    public void AbBankLocatorsAnnotateEveryContainedNodeWithoutBankRoots()
    {
        ProjectionFixture fixture = CreateFixture(CompositionKind.Merge, customWorkflowId: ExperienceIds.AbMerge);
        ActiveSessionSnapshot session = CreateSession(fixture, Slot("dp-input", AuthoringSlotLifecycle.Verified, Capacity),
            Slot("tp-input", AuthoringSlotLifecycle.Verified, Capacity));
        MemoryLayoutSnapshot original = MemoryLayoutProjector.Project(fixture.Capability, session, fixture.Composition);
        var facts = new MemoryLayoutProjectedFacts(original.ReadOnlyRanges, original.DpVersionLocations,
            original.Steps, original.OutputWrites, original.InputAreas);
        var layout = new MemoryLayoutSnapshot(fixture.Capability, session, original.Capacity,
            original.BeforeSegments, original.AfterSegments, original.PendingItems, [],
            [new("first-bank", original.AddressSpaceId, new(0, 8)), new("second-bank", original.AddressSpaceId, new(8, 8))], facts);
        IReadOnlyList<MemoryLayoutNode> roots = MemoryLayoutProjector.ProjectDisplayTree(layout);
        Assert.DoesNotContain(roots, static root => root.Kind == MemoryLayoutNodeKind.Bank);
        Assert.All(Flatten(roots), node => Assert.Equal(node.Ranges.All(new ByteRange(0, 8).Contains) ? "first-bank"
            : node.Ranges.All(new ByteRange(8, 8).Contains) ? "second-bank" : null, node.BankId));
        Assert.Contains(roots, static node => node.BankId == "first-bank");
        Assert.Contains(roots, static node => node.BankId == "second-bank");
        AssertTreeTiles(layout, roots);
    }

    /// <summary>Transparent containers expose profile-declared children and unnamed runs.</summary>
    [Fact]
    public void DeclaredChildrenAndUnmappedGapsTileInputsAndPreserveCoverage()
    {
        MemoryLayoutSnapshot layout = DeclaredLayout();
        IReadOnlyList<MemoryLayoutNode> roots = MemoryLayoutProjector.ProjectDisplayTree(layout);
        MemoryLayoutNode dp = Assert.Single(roots, static node => node.File == MemoryArtifactKind.Dp);
        MemoryLayoutNode tp = Assert.Single(roots, static node => node.File == MemoryArtifactKind.Tp);
        Assert.Equal([MemoryLayoutNodeKind.Gap, MemoryLayoutNodeKind.Region], dp.Children.Select(static child => child.Kind));
        Assert.Equal(["tp-first", null, "tp-later", null], tp.Children.Select(static child => child.Declaration?.RegionId));
        Assert.All(tp.Children, child => Assert.Equal((tp.File, tp.SourceSlotId), (child.File, child.SourceSlotId)));
        Assert.DoesNotContain(roots.SelectMany(static root => root.Children), static node => node.Declaration?.Kind == FirmwareRegionKind.Unmapped);
        AssertTreeTiles(layout, roots);
        Assert.Equal(Flatten(roots).Select(static node => node.Id),
            Flatten(MemoryLayoutProjector.ProjectDisplayTree(layout)).Select(static node => node.Id));
    }

    /// <summary>A whole-input declaration without named descendants does not produce a gap-only child level.</summary>
    [Fact]
    public void AnInputWithoutSmallerDeclarationsRemainsALeaf()
    {
        ProjectionFixture fixture = CreateFixture(CompositionKind.Merge);
        ActiveSessionSnapshot session = CreateSession(fixture, Slot("tp-input", AuthoringSlotLifecycle.Verified, Capacity),
            Slot("dp-input", AuthoringSlotLifecycle.Empty));
        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(fixture.Capability, session, fixture.Composition);
        IReadOnlyList<MemoryLayoutNode> roots = MemoryLayoutProjector.ProjectDisplayTree(layout);
        Assert.Empty(Assert.Single(roots, static root => root.Kind == MemoryLayoutNodeKind.Input).Children);
        Assert.Null(Assert.Single(roots, static root => root.Kind == MemoryLayoutNodeKind.Gap).File);
        AssertTreeTiles(layout, roots);
    }

    /// <summary>Competing declarations retain deterministic priority and tile the remaining ranges.</summary>
    [Fact]
    public void SiblingOverlapUsesStartThenLengthThenOrdinalId()
    {
        MemoryLayoutSnapshot layout = DeclaredLayout();
        FirmwareRegion[] declarations =
        [
            Region("short", null, FirmwareRegionKind.Code, 0, 6),
            Region("z-long", null, FirmwareRegionKind.Code, 0, 8),
            Region("a-long", null, FirmwareRegionKind.Code, 0, 8),
            Region("later", null, FirmwareRegionKind.Command, 4, 8),
        ];
        IReadOnlyList<MemoryLayoutNode> children = MemoryLayoutProjector.ProjectDeclaredChildren(layout,
            declarations, "input", [new(0, Capacity)], MemoryArtifactKind.Dp, "dp-input");
        Assert.Equal(["a-long", "later", null], children.Select(static child => child.Declaration?.RegionId));
        Assert.Equal([new ByteRange(0, 8), new ByteRange(8, 4), new ByteRange(12, 4)], children.SelectMany(static child => child.Ranges));
        AssertTreeTiles(layout, [new("input", MemoryLayoutNodeKind.Input, layout.AddressSpaceId, [new(0, Capacity)],
            MemoryArtifactKind.Dp, "dp-input", null, null, layout.AfterSegments, children)]);
    }

    /// <summary>LDC ownership exposes an opaque area without opening its DP parent or deeper fields.</summary>
    [Fact]
    public void LdcOwnerNamesAnAreaIndependentlyOfItsId()
    {
        MemoryLayoutSnapshot layout = DeclaredLayout();
        FirmwareRegion ldc = new("independent-area", "dp-container", FirmwareRegionOwner.Ldc,
            FirmwareRegionKind.Data, new(4, 4), FirmwareWriteConstraint.Forbidden);
        FirmwareRegion[] declarations =
        [
            Region("image", null, FirmwareRegionKind.Image, 0, 16),
            Region("dp-container", "image", FirmwareRegionKind.Image, 0, 12),
            Region("header-backup", "dp-container", FirmwareRegionKind.Data, 0, 4),
            ldc,
            Region("deeper-field", ldc.RegionId, FirmwareRegionKind.Command, 4, 2),
        ];

        IReadOnlyList<MemoryLayoutNode> children = MemoryLayoutProjector.ProjectDeclaredChildren(layout,
            declarations, "input", [new(0, Capacity)], MemoryArtifactKind.Dp, "dp-input");

        Assert.Same(ldc, Assert.Single(children, static child => child.Declaration?.Owner == FirmwareRegionOwner.Ldc).Declaration);
        Assert.Equal(["dp-container", ldc.RegionId, null], children.Select(static child => child.Declaration?.RegionId));
        Assert.All(children, static child => Assert.Empty(child.Children));
    }

    /// <summary>Logical Customized Merge uses mapping slot facts without physical declarations.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CustomizedMergeKeepsTwoMappingSlotsAndTheUnownedMiddle(bool hasInputAreas)
    {
        CompiledComposition composition = CreateLogicalGeneralMergeComposition();
        ResolvedCapability capability = CreateLogicalGeneralMergeCapability(composition);
        CapabilityRouteIdentity route = capability.Identity;
        var session = new ActiveSessionSnapshot(route.WorkflowId,
            new(route.RouteId, capability.CapabilityFingerprint, null, Token, new(3)),
            true, route.IcId, route.IcCountVariant, route.MapVariant,
            [route.IcId], [route.IcCountVariant], [Slot("source-a", AuthoringSlotLifecycle.Verified, 2),
                Slot("source-b", AuthoringSlotLifecycle.Verified, 2)], null, null, []);
        MemoryLayoutSnapshot layout = MemoryLayoutProjector.Project(capability, session, capability.CompiledComposition);
        if (!hasInputAreas)
        {
            layout = new MemoryLayoutSnapshot(capability, session, layout.Capacity, layout.BeforeSegments,
                layout.AfterSegments, layout.PendingItems, [], [], new(layout.ReadOnlyRanges, layout.DpVersionLocations,
                    layout.Steps, layout.OutputWrites));
        }
        IReadOnlyList<MemoryLayoutNode> roots = MemoryLayoutProjector.ProjectDisplayTree(layout);
        Assert.Equal(["source-a", "source-b"], roots.Where(static root => root.Kind == MemoryLayoutNodeKind.Input).Select(static root => root.SourceSlotId));
        Assert.Equal(new ByteRange(2, 2), Assert.Single(roots, static root => root.Kind == MemoryLayoutNodeKind.Gap).Ranges[0]);
        Assert.Equal([MemoryLayoutNodeKind.Input, MemoryLayoutNodeKind.Gap, MemoryLayoutNodeKind.Input], roots.Select(static root => root.Kind));
        AssertTreeTiles(layout, roots);
    }

    /// <summary>Conflict slices identify the opposite node and propagate to the containing root.</summary>
    [Fact]
    public void ConflictIntersectionsNameTheOtherSideAndMarkRoots()
    {
        MemoryLayoutSnapshot layout = DeclaredLayout();
        IReadOnlyList<MemoryLayoutNode> projected = MemoryLayoutProjector.ProjectDisplayTree(layout);
        MemoryLayoutNode dp = projected[0];
        MemoryLayoutNode tp = projected[1];
        // Admission overlays may describe a rejected draft on top of accepted coverage.
        var overlapping = new MemoryLayoutNode("draft-tp", MemoryLayoutNodeKind.Input, layout.AddressSpaceId,
            dp.Ranges, tp.File, tp.SourceSlotId, null, null, dp.Coverage);
        IReadOnlyDictionary<string, MemoryLayoutNodeProblems> problems = MemoryLayoutProjector.FindNodeProblems(layout,
            [dp, overlapping], [new("overlap", new(2, 2), "Mappings overlap", ["dp-input", "tp-input"])]);
        Assert.Equal(MemoryDiagnosticSeverity.Error, problems[dp.Id].Severity);
        MemoryLayoutNode child = Assert.Single(dp.Children, static child => child.Kind == MemoryLayoutNodeKind.Region);
        Assert.Equal(new MemoryLayoutNodeConflict(new(2, 2), overlapping.Id), Assert.Single(problems[child.Id].Conflicts));
        Assert.Equal(MemoryDiagnosticSeverity.Error, problems[child.Id].Severity);
        Assert.Equal(MemoryDiagnosticSeverity.None, problems[dp.Children[0].Id].Severity);
        AssertTreeTiles(layout, projected);
    }

    /// <summary>Existing segment warnings appear on the input and each affected child without inferred conflicts.</summary>
    [Fact]
    public void DiagnosticsRetainWorstPublishedSeverityPerNode()
    {
        MemoryLayoutSnapshot layout = DeclaredLayout(AuthoringSlotLifecycle.Warning);
        IReadOnlyList<MemoryLayoutNode> roots = MemoryLayoutProjector.ProjectDisplayTree(layout);
        IReadOnlyDictionary<string, MemoryLayoutNodeProblems> problems = MemoryLayoutProjector.FindNodeProblems(layout, roots);
        MemoryLayoutNode tp = Assert.Single(roots, static root => root.File == MemoryArtifactKind.Tp);
        Assert.All(tp.Children.Prepend(tp), node =>
        {
            Assert.Equal(MemoryDiagnosticSeverity.Warning, problems[node.Id].Severity);
            Assert.Empty(problems[node.Id].Conflicts);
        });
        AssertTreeTiles(layout, roots);
    }

    private static MemoryLayoutSnapshot DeclaredLayout(AuthoringSlotLifecycle tpLifecycle = AuthoringSlotLifecycle.Verified)
    {
        FirmwareRegion[] regions =
        [
            Region("image", null, FirmwareRegionKind.Image, 0, 16),
            Region("dp-code", "image", FirmwareRegionKind.Code, 0, 8),
            Region("dp-head", "dp-code", FirmwareRegionKind.Unmapped, 0, 2),
            Region("dp-body", "dp-code", FirmwareRegionKind.Code, 2, 6),
            Region("tp-code", "image", FirmwareRegionKind.Code, 8, 8),
            Region("tp-first", "tp-code", FirmwareRegionKind.Command, 8, 2),
            Region("tp-gap", "tp-code", FirmwareRegionKind.Unmapped, 10, 2),
            Region("tp-later", "tp-code", FirmwareRegionKind.Data, 12, 2),
            Region("tp-tail", "tp-code", FirmwareRegionKind.Unmapped, 14, 2),
        ];
        CompositionPlan plan = new(ImageInitialization.Blank("output-image", Capacity, 0), MergePlan().AddressSpaces,
            [CompositionOperation.CopyRange("dp", 1, "dp-input", new(0, 8), "output-image", new(0, 8), OverlapPolicy.Reject, "DP"),
             CompositionOperation.CopyRange("tp", 2, "tp-input", new(8, 8), "output-image", new(8, 8), OverlapPolicy.Reject, "TP")]);
        ProjectionFixture fixture = CreateFixture(CompositionKind.Merge, plan, customRegions: regions);
        return MemoryLayoutProjector.Project(fixture.Capability, CreateSession(fixture,
            Slot("dp-input", AuthoringSlotLifecycle.Verified, Capacity), Slot("tp-input", tpLifecycle, Capacity)), fixture.Composition);
    }

    private static FirmwareRegion Region(string id, string? parent, FirmwareRegionKind kind, long start, long length)
    {
        return new(id, parent, kind == FirmwareRegionKind.CtrlRam ? FirmwareRegionOwner.Tp
            : kind == FirmwareRegionKind.Unmapped ? FirmwareRegionOwner.Unknown : FirmwareRegionOwner.System,
            kind, new(start, length), kind == FirmwareRegionKind.Unmapped ? FirmwareWriteConstraint.Forbidden : FirmwareWriteConstraint.ExplicitRange);
    }

    internal static IEnumerable<MemoryLayoutNode> Flatten(IReadOnlyList<MemoryLayoutNode> roots)
    {
        return roots.SelectMany(static root => root.Children.Prepend(root));
    }

    internal static void AssertTreeTiles(MemoryLayoutSnapshot layout, IReadOnlyList<MemoryLayoutNode> roots)
    {
        IReadOnlyList<ByteRange> expected = layout.WorkflowId == ExperienceIds.CtrlRamReplace
            ? MemoryLayoutNode.Merge(layout.AfterSegments.Where(segment => segment.ContentRole == MemoryContentRole.CtrlRam && !segment.IsReferenceContent && segment.ContentSource is not null).Select(segment => segment.Range))
            : [new ByteRange(0, layout.Capacity)];
        Assert.Equal(expected, MemoryLayoutNode.Merge(roots.SelectMany(static root => root.Ranges)));
        MemoryLayoutNode[] nodes = [.. Flatten(roots)];
        Assert.Equal(nodes.Length, nodes.Select(static node => node.Id).Distinct(StringComparer.Ordinal).Count());
        foreach (MemoryLayoutNode node in nodes)
        {
            Assert.All(node.Children, static child => Assert.Empty(child.Children));
            if (node.Children.Count > 0)
            {
                Assert.Equal(node.Ranges, MemoryLayoutNode.Merge(node.Children.SelectMany(static child => child.Ranges)));
            }
            Assert.Equal(node.Ranges, MemoryLayoutNode.Merge(node.Coverage.Select(static segment => segment.Range)));
            Assert.All(node.Coverage, segment => Assert.Contains(layout.AfterSegments, original =>
                original.SegmentId == segment.SegmentId && original.Range.Contains(segment.Range) &&
                original.ContentSource == segment.ContentSource && original.Disposition == segment.Disposition));
        }
    }
}
