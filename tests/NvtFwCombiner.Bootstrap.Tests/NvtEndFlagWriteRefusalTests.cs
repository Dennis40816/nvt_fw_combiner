// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.V2;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>Verifies the shared IC/V2 version lowerer refuses moved read evidence before creating writes.</summary>
public sealed class NvtEndFlagWriteRefusalTests
{
    /// <summary>Fallback metadata cannot become source patches or postbuild write ranges.</summary>
    [Fact]
    public void SharedRuntimeVersionLoweringRefusesFallback()
    {
        FirmwareFamilyResolutionDefinition family = NvtEndFlagTestData.Family();
        FirmwareMapResolutionResult resolved = family.ResolveMap(new FirmwareMapResolutionInputs("NT-SYNTHETIC",
            ExperienceIds.StandardMerge, NvtEndFlagTestData.Capacity, null,
            [new FirmwareArtifactPayload("reference-base", NvtEndFlagTestData.Image())]));
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap map =
            Assert.IsType<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>(resolved.ResolvedMap);
        V2RuntimeReferenceReplaceFirmwareVersionEdit edit = new(new ByteRange(0x1100, 2), new ByteRange(0x1111, 1),
            0x27, 4, "test.invalid", "test.mismatch");
        List<CompositionIssue> issues = [];

        FirmwareVersionLowering.RuntimeFirmwareVersionEditLowering lowered = FirmwareVersionLowering.LowerRuntimeFirmwareVersionEdit(
            "output-image", "reference-base", map, true, true, edit,
            map.ImageMap.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal), issues);

        Assert.Empty(lowered.Operations);
        Assert.Empty(lowered.PostbuildWriteRanges);
        Assert.Equal(FirmwareNvtEndFlag.FallbackWriteRefusalCode, Assert.Single(issues).Code);
        Assert.Equal(0x2000, Assert.Single(map.ResolvedMetadataStructures).LocatorOutcome.ResolvedRange.Range.Start);
        Assert.Equal(NvtEndFlagTestData.DeclaredMarker, map.NvtEndFlagResolution.EndFlag!.Position.Range.Start);
    }
}
