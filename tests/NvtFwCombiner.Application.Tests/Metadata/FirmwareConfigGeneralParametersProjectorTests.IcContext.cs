// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Metadata;

public sealed partial class FirmwareConfigGeneralParametersProjectorTests
{
    /// <summary>An IC reader retains display facts but returns no family-bound event observation.</summary>
    [Fact]
    public void IcEventBufferObservationReturnsNullWithoutThrowing()
    {
        MetadataInspectionResult inspection = Assert.Single(CreateSnapshot().Results);
        MetadataPlanEntry original = inspection.PlanEntry.Definition;
        FirmwareImageMap map = FirmwareImageMapTestFactory.CreateDirect("map", "flash",
            new FirmwareMapApplicability(["NT-SYNTHETIC"], [ExperienceIds.StandardMerge],
                TopologyRequirement.NoTopologyConstraint(), CapacityBytes),
            FirmwareImageMapCoveragePolicy.CompleteWithExplicitGaps,
            [new FirmwareRegionSet("regions", "flash", original.ImageMap.Regions, ["synthetic-evidence"])],
            [original.MetadataSetBinding.Value], ["synthetic-evidence"]);
        IcPhysicalMapCompilationContext context = new(IcCompilationContractTestFixture.Identity(),
            ExperienceIds.StandardMerge, "map", map.Geometry, [],
            topologyRequirement: map.Applicability.TopologyRequirement, metadataMap: map);
        MetadataPlanSourceIdentity source = MetadataPlanSourceIdentity.ForIcSource("synthetic", "1.0.0", context.IcIdentity!);
        FirmwareMapFactBinding<FirmwareMetadataSet> binding = map.MetadataSetBindings[0];
        MetadataPlanEntry entry = MetadataPlanEntry.ForIcContext("metadata", ArtifactBindingId, ArtifactBindingId,
            context, map, binding, binding.Value.Structures[0], original.TargetReferences, original.Purposes, [], source);
        ResolvedMetadataPlan plan = new MetadataPlanDefinition([entry], source).Resolve(new ResolutionToken("synthetic"));
        byte[] image = CreateArtifactBytes(true, 0x10, 1);
        long start = inspection.Resolution?.Resolved?.LocatorOutcome.ResolvedRange.Range.Start ??
            throw new InvalidOperationException("The synthetic observation must resolve.");

        Assert.NotNull(FirmwareConfigGeneralParametersProjector.ReadGeneralParameters(plan, image, start));
        Assert.Null(FirmwareConfigGeneralParametersProjector.ReadObservation(plan, image, start));
    }
}
