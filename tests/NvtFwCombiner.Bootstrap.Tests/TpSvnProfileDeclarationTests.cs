using NvtFwCombiner.Bootstrap.Tests.IcFiles;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>TP-SVN-MODEL-1113-01 owner-offset Golden evidence and display-only publication contracts.</summary>
public sealed class TpSvnProfileDeclarationTests
{
    private const string DefinitionId = "tp-svn";
    private const string HeaderCopyStructureId = "tp-svn-header-copy";
    private const string GoldenRoot = "golden/canonical";

    /// <summary>Decision 45: Header copy start + 0x24 per IC (bank-local in AB images).</summary>
    private static readonly Dictionary<string, long> HeaderCopyStampByIc = new(StringComparer.Ordinal)
    {
        ["NT51923"] = 0x30334,
        ["NT51917"] = 0x32DE4,
        ["NT51927"] = 0x32DE4,
        ["NT51928"] = 0x32DE4,
        ["NT51919"] = 0x27F14,
        ["NT51929"] = 0x27F14,
        ["NT51932"] = 0x27F14,
        ["NT51950"] = 0x2D330,
        ["NT51951"] = 0x2D330,
    };

    /// <summary>Decision 45: NT51926 variants; owner TP overview: NT51925 2.0.0 Header Copy + 0x24.</summary>
    private static readonly Dictionary<string, long> VersionedHeaderCopyStampByMap = new(StringComparer.Ordinal)
    {
        ["nt51925-ctrlram-fw200-single-tp-work-192k"] = 0x2E9A4,
        ["nt51925-ctrlram-fw200-single-full-flash-256k"] = 0x2E9A4,
        ["nt51925-ctrlram-fw200-cascade-tp-work-192k"] = 0x2E9A4,
        ["nt51925-ctrlram-fw200-cascade-full-flash-256k"] = 0x2E9A4,
        ["nt51926-ctrlram-fw141-tp-work-240k"] = 0x32F74,
        ["nt51926-ctrlram-fw141-full-flash-256k"] = 0x32F74,
        ["nt51926-ctrlram-fw200-tp-work-240k"] = 0x32A94,
        ["nt51926-ctrlram-fw200-full-flash-256k"] = 0x32A94,
    };

    /// <summary>P0-3: TP start + 0x24 per IC.</summary>
    private static readonly Dictionary<string, long> MainStampByIc = new(StringComparer.Ordinal)
    {
        ["NT51917"] = 0x24,
        ["NT51923"] = 0x24,
        ["NT51925"] = 0x24, // Prepared option A, pending official owner evidence.
        ["NT51926"] = 0x24,
        ["NT51927"] = 0x24,
        ["NT51928"] = 0x24,
        ["NT51919"] = 0x7024,
        ["NT51929"] = 0x7024,
        ["NT51932"] = 0x7024,
        ["NT51950"] = 0xA024,
        ["NT51951"] = 0xA024,
    };

    /// <summary>
    /// Every CtrlRAM Replace layout declares its available SVN stamp at the owner position, through the
    /// one canonical definition; NT51926 versioned layouts keep their positions. NT51925 1.x uses the original TP header.
    /// </summary>
    [Fact]
    public void ResolveTpSvnEveryCtrlRamLayoutStampMatchesOwnerHeaderPosition()
    {
        SortedSet<string> covered = new(StringComparer.Ordinal);
        SortedSet<string> nt51926Maps = new(StringComparer.Ordinal);
        FirmwareMetadataStructureDefinition? canonical = null;
        foreach ((FirmwareFamilyResolutionDefinition family, FirmwareImageMap map) in CtrlRamReplaceMaps())
        {
            bool originalNt51925Header = map.Applicability.MemberIds.Contains("NT51925", StringComparer.Ordinal) &&
                map.MapId.Contains("fw141", StringComparison.Ordinal);
            FirmwareResolvedMetadataStructure resolved = originalNt51925Header
                ? ResolveOriginalHeader(family, map, new byte[map.CapacityBytes])
                : ResolveHeaderCopy(family, map, new byte[map.CapacityBytes]);
            Assert.Equal(DefinitionId, resolved.StructureDefinition.Definition.DefinitionId);
            Assert.Equal(CompositionAddressSpaceIds.ReferenceBase, resolved.StructureDefinition.ArtifactBindingId);
            canonical ??= resolved.StructureDefinition.Definition;
            Assert.Same(canonical, resolved.StructureDefinition.Definition);
            foreach (string member in map.Applicability.MemberIds)
            {
                long expected = originalNt51925Header ? 0x24 : member is "NT51925" or "NT51926"
                    ? VersionedHeaderCopyStampByMap[map.MapId]
                    : HeaderCopyStampByIc[member];
                Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(expected, 4)),
                    resolved.LocatorOutcome.ResolvedRange);
                _ = covered.Add(member);
            }

            if (!originalNt51925Header && map.Applicability.MemberIds.Any(static member => member is "NT51925" or "NT51926"))
            {
                _ = nt51926Maps.Add(map.MapId);
            }
        }

        Assert.Equal(MainStampByIc.Keys.Order(StringComparer.Ordinal), covered);
        Assert.Equal(VersionedHeaderCopyStampByMap.Keys.Order(StringComparer.Ordinal), nt51926Maps);
    }

    /// <summary>
    /// Golden CtrlRAM inputs carry their Header-copy stamp exactly at the position of their declared layout; the
    /// expected bytes are read directly at the owner offset. For NT51926 the other variant's position does not hold
    /// the stamp (fw1.4.1 files read FE at 0x32A94, fw2.0.0 files read 00 at 0x32F74), so only the declared variant
    /// can locate it.
    /// </summary>
    [Theory]
    [InlineData("NT51923/ctrlram-replace/fw1.4.1/single/nt51923-fw141-single-auto-prj-662-20260717/inputs/NT51923_TPFW_T81_20260430.bin", "nt51923-ctrlram-fw141-single-tp-work-240k", 0x30334, null)]
    [InlineData("NT51923/ctrlram-replace/fw1.4.1/single/nt51923-fw141-single-auto-prj-662-20260717/expected/NT51923TT_Flashcode_TM_TL129VVKS05-00_BYD_V06_D80T81_20260601.bin", "nt51923-ctrlram-fw141-single-full-flash", 0x30334, null)]
    [InlineData("NT51926/ctrlram-replace/fw1.4.1/single/nt51926-fw141-single-auto-prj-747-20260717/inputs/nt51926_fw_80.bin", "nt51926-ctrlram-fw141-tp-work-240k", 0x32F74, "FEFEFEFE")]
    [InlineData("NT51926/ctrlram-replace/fw1.4.1/single/nt51926-fw141-single-auto-prj-747-20260717/expected/NT51926_Flashcode_TM_TL080JFKS07-00_SKYWORTH_D80T80_20260522.bin", "nt51926-ctrlram-fw141-full-flash-256k", 0x32F74, "FEFEFEFE")]
    [InlineData("NT51926/ctrlram-replace/fw2.0.0/single/nt51926-fw200-single-auto-prj-597-20260718/inputs/NT51926_CommonFW_2.0.0_Single_TPFW.bin", "nt51926-ctrlram-fw200-tp-work-240k", 0x32A94, "00000000")]
    [InlineData("NT51926/ctrlram-replace/fw2.0.0/single/nt51926-fw200-single-auto-prj-597-20260718/expected/NT51926_FlashCode_D02TFF_20260718.bin", "nt51926-ctrlram-fw200-full-flash-256k", 0x32A94, "00000000")]
    [InlineData("NT51927/ctrlram-replace/fw1.4.1/single/nt51927-fw141-single-auto-prj-529-20260717/inputs/51927_TPFW_T01_20251205.bin", "nt51927-ctrlram-fw141-single-tp-work-212k", 0x32DE4, null)]
    [InlineData("NT51927/ctrlram-replace/fw1.4.0/cascade-3/nt51927-3chip-self-20260705/inputs/nt51927-3ic-tm-tl177xfks03-gm-d08t9b-20260703.bin", "nt51927-ctrlram-fw140-threechip-full-flash", 0x32DE4, null)]
    [InlineData("NT51928/standard-merge/gen-flash/topology-unscoped/nt51928-gen-flash/expected/nt51928-expected-output.bin", "nt51928-ctrlram-fw141-single-full-flash", 0x32DE4, null)]
    [InlineData("NT51929/ctrlram-replace/fw2.0.0/single/nt51929-fw200-single-auto-prj-594-20260717/inputs/nt51929_TPFW_T05_20260611.bin", "nt51929-ctrlram-fw200-single-full-flash", 0x27F14, null)]
    [InlineData("NT51932/ctrlram-replace/fw2.0.0/cascade-3/nt51932-fw200-cascade3-auto-prj-525-20260718/inputs/NT51932_TPFW_CASCADE_3.bin", "nt51932-ctrlram-fw200-cascade-full-flash", 0x27F14, null)]
    [InlineData("NT51950/ctrlram-replace/fw2.0.0/single/nt51950-fw200-single-auto-prj-676-20260717/inputs/nt51950_fw.bin", "nt51950-ctrlram-fw200-single-tp-work", 0x2D330, null)]
    [InlineData("NT51951/ctrlram-replace/fw2.0.0/single/nt51951-fw200-single-auto-prj-695-20260718/expected/nt51951-expected-output.bin", "nt51951-ctrlram-fw200-single-full-flash", 0x2D330, null)]
    public void GoldenInputsCarryTheHeaderCopyStampAtTheirDeclaredLayoutPosition(
        string goldenPath, string mapId, long ownerOffset, string? otherVariantBytes)
    {
        byte[] image = ReadGolden(goldenPath);
        (FirmwareFamilyResolutionDefinition family, FirmwareImageMap map) = CtrlRamReplaceMap(mapId);
        Assert.Equal(map.CapacityBytes, image.Length);

        FirmwareResolvedMetadataStructure resolved = ResolveHeaderCopy(family, map, image);

        Assert.Equal(new FirmwareAddressedRange("flash", new ByteRange(ownerOffset, 4)), resolved.LocatorOutcome.ResolvedRange);
        GoldenAssert.AssertValueEqualsGolden(Convert.ToHexString(image, (int)ownerOffset, 4), StampHex(resolved));
        if (otherVariantBytes is not null)
        {
            long otherOffset = ownerOffset == 0x32F74 ? 0x32A94 : 0x32F74;
            GoldenAssert.AssertValueEqualsGolden(otherVariantBytes, Convert.ToHexString(image, (int)otherOffset, 4));
            Assert.NotEqual(otherVariantBytes, StampHex(resolved));
        }
    }

    /// <summary>
    /// AB images keep one Header copy per bank at the bank-local position of the existing same-IC local CtrlRAM
    /// parent; the stamp is read from each bank slice without comparing A and B. The 1 MiB NT51951 Common and NT51950
    /// Common cascade images with 512 KiB banks are synthetic (no Golden), built from Golden banks with a different B
    /// stamp; the NT51950 cascade local parent covers the first 256 KiB of each 512 KiB bank.
    /// </summary>
    [Theory]
    [InlineData("NT51929/ab-merge/t05-d06/topology-unscoped/nt51929-ab-t05-d06/expected/NT51929ZT_Flashcode_TM_TL150UQAS01-00_Stellantis_V28_D06T05_20260611_AB.bin", "nt51929-ctrlram-fw200-single-full-flash", 0x40000, 0x27F14)]
    [InlineData("NT51950/ab-merge/boe-d82t80/topology-unscoped/nt51950-ab-boe-d82t80/expected/NT51950_FlashCode_BOE1720_BOEVX_2560x1660_A_D82T80_B_D82T80_20260616_BOE.bin", "nt51950-ctrlram-fw200-single-full-flash", 0x40000, 0x2D330)]
    [InlineData("NT51950/ab-merge/osd-d03t02/single/nt51950-ab-osd-d03t02-20260924/expected/NT51950TT_Flashcode_BOE_NIO_Hiway_A_D03T02_B_D03T02_NioHiway_20260924.bin", "nt51950-ctrlram-fw200-single-full-flash", 0x40000, 0x2D330)]
    [InlineData(null, "nt51951-ctrlram-fw200-single-full-flash", 0x80000, 0x2D330)]
    [InlineData(null, "nt51950-ctrlram-fw1x-cascade-full-flash", 0x80000, 0x2D330)]
    public void AbImagesCarryEachBankHeaderCopyStampBankLocally(
        string? goldenPath, string localMapId, int bankLength, long ownerOffset)
    {
        ArgumentNullException.ThrowIfNull(localMapId);
        byte[] image = goldenPath is not null ? ReadGolden(goldenPath)
            : localMapId.StartsWith("nt51951", StringComparison.Ordinal) ? CreateSyntheticNt51951CommonImage()
            : CreateSyntheticNt51950CommonCascadeImage();
        (FirmwareFamilyResolutionDefinition family, FirmwareImageMap map) = CtrlRamReplaceMap(localMapId);
        Assert.True(map.CapacityBytes <= bankLength);
        string[] stamps = new string[2];
        for (int bank = 0; bank < 2; bank++)
        {
            byte[] bankBytes = image.AsSpan(bank * bankLength, (int)map.CapacityBytes).ToArray();
            FirmwareResolvedMetadataStructure resolved = ResolveHeaderCopy(family, map, bankBytes);
            Assert.Equal(new ByteRange(ownerOffset, 4), resolved.LocatorOutcome.ResolvedRange.Range);
            stamps[bank] = StampHex(resolved);
            GoldenAssert.AssertValueEqualsGolden(Convert.ToHexString(image, (int)((bank * bankLength) + ownerOffset), 4), stamps[bank]);
        }

        if (goldenPath is null)
        {
            Assert.NotEqual(stamps[0], stamps[1]);
        }
    }

    /// <summary>Decision 43: no publication binds Header-copy SVN, and main SVN is display-only.</summary>
    [Fact]
    public void HeaderCopyStampIsNeverBoundRequiredOrDisplayed()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcPublishedMetadataBinding[] bindings = [.. catalog.PublishedRoutes
            .SelectMany(static route => route.Profiles)
            .SelectMany(static profile => profile.MetadataPlan)];
        Assert.NotEmpty(bindings);
        Assert.DoesNotContain(bindings, static binding => binding.StructureId == HeaderCopyStructureId);
        IcPublishedMetadataBinding[] stamps = [.. bindings.Where(static binding =>
            binding.StructureId is "tp-svn" or "tp-a-svn" or "tp-b-svn")];
        Assert.NotEmpty(stamps);
        Assert.All(stamps, static binding => Assert.Equal(["display"], binding.Purposes));
    }

    private static (FirmwareFamilyResolutionDefinition Family, FirmwareImageMap Map)[] CtrlRamReplaceMaps()
    {
        IcBuiltInFirmwareSource source = Assert.IsType<IcBuiltInFirmwareSource>(CompositionHostServices.CreateBuiltInFirmwareSource());
        return [.. source.ReadMetadataFamilies().Require().SelectMany(static item => item.Family.ImageMaps
            .Where(static map => map.Applicability.ModeIds.SequenceEqual([ExperienceIds.CtrlRamReplace]))
            .Select(map => (item.Family, Map: map)))];
    }

    private static (FirmwareFamilyResolutionDefinition Family, FirmwareImageMap Map) CtrlRamReplaceMap(string mapId)
    {
        return Assert.Single(CtrlRamReplaceMaps(), candidate => candidate.Map.MapId == mapId);
    }

    private static FirmwareResolvedMetadataStructure ResolveHeaderCopy(
        FirmwareFamilyResolutionDefinition family, FirmwareImageMap map, byte[] image)
    {
        FirmwareMetadataStructureResolution resolution = family.ResolveMetadataStructure(
            map.MapId, HeaderCopyStructureId,
            new FirmwareMapResolutionInputs(map.Applicability.MemberIds[0], "ctrlram-replace", map.CapacityBytes,
                requestedTopology: MetadataTopology(map), [new FirmwareArtifactPayload(CompositionAddressSpaceIds.ReferenceBase, image)]));
        return Assert.IsType<FirmwareResolvedMetadataStructure>(resolution.Resolved);
    }

    private static FirmwareResolvedMetadataStructure ResolveOriginalHeader(
        FirmwareFamilyResolutionDefinition family, FirmwareImageMap map, byte[] image)
    {
        FirmwareMetadataStructureResolution resolution = family.ResolveMetadataStructure(
            map.MapId, DefinitionId,
            new FirmwareMapResolutionInputs("NT51925", "ctrlram-replace", map.CapacityBytes,
                requestedTopology: MetadataTopology(map),
                [new FirmwareArtifactPayload(CompositionAddressSpaceIds.ReferenceBase, image)]));
        Assert.False(family.TryResolveStructure(map.MapId, HeaderCopyStructureId, out _));
        return Assert.IsType<FirmwareResolvedMetadataStructure>(resolution.Resolved);
    }

    private static TopologySelection? MetadataTopology(FirmwareImageMap map)
    {
        return map.Applicability.MemberIds.Contains("NT51925", StringComparer.Ordinal)
            ? new TopologySelection(map.Applicability.TopologyRequirement.Kind == TopologyRequirementKind.SingleChip ? 1 : 2,
                "test", TopologySelectionSource.Requested, "ic-number")
            : null;
    }

    private static string StampHex(FirmwareResolvedMetadataStructure resolved)
    {
        string Field(string fieldId)
        {
            return Assert.Single(resolved.DecodedStructure.Facts, fact => fact.FieldId == fieldId).Value.BytesValue!.Hex;
        }

        return (Field("svn-flags") + Field("svn-revision")).ToUpperInvariant();
    }

    private static byte[] ReadGolden(string relativePath)
    {
        return File.ReadAllBytes(RepositoryPaths.FromTestData($"{GoldenRoot}/{relativePath}"));
    }

    private static byte[] CreateSyntheticNt51950CommonCascadeImage()
    {
        byte[] bank = ReadGolden("NT51950/ctrlram-replace/fw2.0.0/single/nt51950-fw200-single-auto-prj-676-20260717/expected/NT51950_Flashcode_BOE1540_Faurecia_Chery_D86T80_20260709.bin");
        byte[] image = new byte[0x100000];
        image.AsSpan().Fill(0xFF);
        bank.CopyTo(image, 0);
        bank.CopyTo(image, 0x80000);
        image.AsSpan(0x80000 + 0x2D330, 4).Clear();
        image[0x80000 + 0x2D330] = 0x80;
        image[0x80000 + 0x2D333] = 0x19;
        return image;
    }

    private static byte[] CreateSyntheticNt51951CommonImage()
    {
        byte[] bank = ReadGolden(
            "NT51951/ctrlram-replace/fw2.0.0/single/nt51951-fw200-single-auto-prj-695-20260718/expected/nt51951-expected-output.bin");
        byte[] image = new byte[0x100000];
        bank.CopyTo(image, 0);
        bank.CopyTo(image, 0x80000);
        image.AsSpan(0x80000 + 0x2D330, 4).Clear();
        image[0x80000 + 0x2D330] = 0x60;
        image[0x80000 + 0x2D331] = 0x21;
        return image;
    }
}
