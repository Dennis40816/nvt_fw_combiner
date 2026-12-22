// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Application.Tests.Metadata;

/// <summary>Compares IC observations with the exact canonical V2 projection.</summary>
public sealed partial class FirmwareConfigGeneralParametersProjectorTests
{
    /// <summary>An IC reader retains the exact V2 observation under its admitted tree identity.</summary>
    [Theory]
    [InlineData(null, 1, 0xA3)]
    [InlineData(FirmwareConfigGeneralParametersContract.EventBufferFormatVersion, 1, null)]
    [InlineData(null, 2, null)]
    public void IcEventBufferObservationMatchesV2WithExactSourceIdentity(string? omittedFieldId, int eventFieldWidth, int? expectedValue)
    {
        MetadataInspectionResult inspection = Assert.Single(CreateSnapshot(omittedFieldId, eventFieldWidth: eventFieldWidth).Results);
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
        ResolvedMetadataPlan v2Plan = new MetadataPlanDefinition([original]).Resolve(new ResolutionToken("synthetic"));
        CanonicalGeneralParametersObservation expected = Assert.IsType<CanonicalGeneralParametersObservation>(
            FirmwareConfigGeneralParametersProjector.ReadObservation(v2Plan, image, start));
        Assert.Equal((byte?)expectedValue, expected.EventBuffer?.Value);
        Assert.Equal(expected with
        {
            EventBuffer = expected.EventBuffer is { } expectedEvent
                ? expectedEvent with { FamilyContentHash = context.IcIdentity!.Tree.TreeDigest } : null,
        }, FirmwareConfigGeneralParametersProjector.ReadObservation(plan, image, start));
    }
}
