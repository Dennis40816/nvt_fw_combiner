// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Metadata;

public sealed partial class TpSvnMetadataProjectorTests
{
    /// <summary>An IC entry reads its stamp under the exact topology its physical map was compiled with.</summary>
    [Fact]
    public void IcEntryWithTopologyBoundMapReadsTheStamp()
    {
        MetadataPlanEntry original = Assert.Single(CreatePlan(0x24).Entries).Definition;
        FirmwareImageMap map = FirmwareImageMapTestFactory.CreateDirect("map", "flash",
            new FirmwareMapApplicability(["NT-SYNTHETIC"], [ExperienceIds.AbMerge],
                TopologyRequirement.RequireSingleChip(), CapacityBytes),
            FirmwareImageMapCoveragePolicy.CompleteWithExplicitGaps,
            [new FirmwareRegionSet("physical", "flash", original.ImageMap.Regions, ["synthetic-tp-svn-contract"])],
            [original.MetadataSetBinding.Value], ["synthetic-tp-svn-contract"]);
        IcPhysicalMapCompilationContext context = new(IcCompilationContractTestFixture.Identity(),
            ExperienceIds.AbMerge, "map", map.Geometry, [],
            new TopologySelection(1, "1-ic", TopologySelectionSource.Requested, "ic-count"),
            topologyRequirement: map.Applicability.TopologyRequirement, metadataMap: map);
        MetadataPlanSourceIdentity source = MetadataPlanSourceIdentity.ForIcSource("synthetic", "1.0.0", context.IcIdentity!);
        FirmwareMapFactBinding<FirmwareMetadataSet> binding = map.MetadataSetBindings[0];
        MetadataPlanEntry entry = MetadataPlanEntry.ForIcContext("tp-svn-display", SpaceId, SpaceId,
            context, map, binding, binding.Value.Structures[0], original.TargetReferences, original.Purposes, [], source);
        ResolvedMetadataPlan plan = new MetadataPlanDefinition([entry], source).Resolve(new ResolutionToken("synthetic"));
        byte[] stamp = [0xC0, 0x19, 0x49, 0x14];

        TpSvnObservation observation = Assert.IsType<TpSvnObservation>(
            TpSvnMetadataProjector.Read(plan, SpaceId, CreateImage(0x24, stamp)));

        Assert.Equal(stamp, observation.RawBytes.ToArray());
        Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(0x24, 4)), observation.Range);
    }
}
