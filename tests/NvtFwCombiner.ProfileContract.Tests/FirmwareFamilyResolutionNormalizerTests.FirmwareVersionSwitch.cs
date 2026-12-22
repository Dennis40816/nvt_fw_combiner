// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;
using NvtFwCombiner.Profiles.FirmwareFamilies;

namespace NvtFwCombiner.ProfileContract.Tests;

/// <summary>Uses the existing synthetic family to check optional version-write lowering.</summary>
public sealed partial class FirmwareFamilyResolutionNormalizerTests
{
    /// <summary>A disabled version-write feature refuses an edit without producing patches or postbuild write authority.</summary>
    [Fact]
    public void DisabledFirmwareVersionEditRefusesPatches()
    {
        FirmwareFamilyResolutionDefinition family = FirmwareFamilyResolutionNormalizer.Normalize(
            Document(includePredicate: false), FamilyHash);
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap map = Assert.IsType<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>(
            family.ResolveMap(Inputs([0xAA, 0x41, 0x02, 0x00, .. new byte[12]])).ResolvedMap);
        V2RuntimeReferenceReplaceFirmwareVersionEdit edit = new(new ByteRange(0, 2), new ByteRange(2, 1),
            0x12, 0x34, "invalid-output", "mismatch-output");
        List<CompositionIssue> issues = [];

        FirmwareVersionLowering.RuntimeFirmwareVersionEditLowering lowered = FirmwareVersionLowering.LowerRuntimeFirmwareVersionEdit(
            CompositionAddressSpaceIds.OutputImage, "tp-firmware", map, true, true, edit,
            map.ImageMap.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal), issues, enabled: false);

        Assert.Empty(lowered.Operations);
        Assert.Empty(lowered.PostbuildWriteRanges);
        CompositionIssue refusal = Assert.Single(issues);
        Assert.Equal("profile.v2.runtime-reference-replace.firmware-version-edit-invalid", refusal.Code);
        Assert.Equal("Firmware version editing is disabled for this IC.", refusal.Message);
    }
}
