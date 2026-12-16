// Copyright (c) 2026. All rights reserved.

using System.Buffers.Binary;
using NvtFwCombiner.Contracts.Firmware;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.FirmwareFamilies;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.ProfileContract.Tests;

/// <summary>Exercises declared rules through strict envelope decoding and the shared Domain resolver.</summary>
public sealed class FirmwareNvtEndFlagRuleTests
{
    private const string Hash = "dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd";
    private const string Document = """
        {"schemaVersion":"1.3","familyId":"synthetic","familyVersion":"1.0.0",
        "members":[{"memberId":"NT00001","displayName":"Synthetic IC"}],"capabilities":[],
        "regionSets":[{"regionSetId":"physical","addressSpaceId":"flash","regions":[
          {"regionId":"root","owner":"system","kind":"image","range":{"start":0,"length":65536},
          "writeConstraint":"forbidden","alignment":1}],"evidenceRefs":["synthetic"]}],
        "metadataSets":[{"metadataSetId":"metadata","evidenceRefs":["synthetic"],"structures":[
          {"structureId":"header","artifactBindingId":"tp","length":17,
           "locator":{"kind":"absolute-range","allowedResultRegionId":"root",
             "range":{"addressSpaceId":"flash","start":0,"length":17}},"fields":[
            {"fieldId":"dlm-start","offset":0,"widthBytes":4,"encoding":"unsigned-integer","byteOrder":"little"},
            {"fieldId":"dlm-size","offset":4,"widthBytes":4,"encoding":"unsigned-integer","byteOrder":"little"},
            {"fieldId":"diff-start","offset":8,"widthBytes":4,"encoding":"unsigned-integer","byteOrder":"little"},
            {"fieldId":"diff-size","offset":12,"widthBytes":4,"encoding":"unsigned-integer","byteOrder":"little"},
            {"fieldId":"count","offset":16,"widthBytes":1,"encoding":"unsigned-integer","byteOrder":"little"}],
           "assertions":[],"structureKind":"tp-flash-header","tpFlashHeader":{
            "spans":[{"spanId":"header","range":{"start":0,"length":17}}],"fieldSemantics":[
             {"fieldId":"dlm-start","spanId":"header","subject":"dlm","role":"tp-bin-start-address",
              "storedAddress":{"addressSpaceId":"flash","basis":"tp-bin-offset"}},
             {"fieldId":"dlm-size","spanId":"header","subject":"dlm","role":"size"},
             {"fieldId":"diff-start","spanId":"header","subject":"dlm-difference","role":"tp-bin-start-address",
              "storedAddress":{"addressSpaceId":"flash","basis":"tp-bin-offset"}},
             {"fieldId":"diff-size","spanId":"header","subject":"dlm-difference","role":"size"},
             {"fieldId":"count","spanId":"header","subject":"header","role":"option"}],"fieldSeries":[],"fieldGroups":[]}},
          {"structureId":"backup","artifactBindingId":"tp","length":128,"fields":[],"assertions":[],
           "locator":{"kind":"marker-relative","allowedResultRegionId":"root",
            "searchRange":{"addressSpaceId":"flash","start":4096,"length":61440},
            "markerHex":"004e5654","selection":{"kind":"unique"},"resultOffset":-4092}}]}],
        "imageMaps":[{"mapId":"map","addressSpaceId":"flash","applicability":{"memberIds":["NT00001"],
          "modeIds":["standard"],"topologyRequirement":{"kind":"none"},"capacityBytes":65536},
          "coveragePolicy":"complete-with-explicit-gaps","regionSetIds":["physical"],"metadataSetIds":["metadata"],
          "evidenceRefs":["synthetic"],"tpReadArea":{"addressSpaceId":"flash","start":0,"length":65536},
          "nvtEndFlagRule":RULE}],"factAliases":[],"evidenceRefs":["synthetic"]}
        """;

    /// <summary>Hand-calculated ends pin 4K alignment and full slave stride, including the single-IC DLM route.</summary>
    [Theory]
    [InlineData("dlm-end", 0x2000, 0x1000, 1, 0x3000)]
    [InlineData("dlm-end", 0x2000, 0x1001, 1, 0x4000)]
    [InlineData("diff-dlm-end", 0x2000, 0x1000, 1, 0x3000)]
    [InlineData("diff-dlm-end", 0x2000, 0x1000, 2, 0x6000)]
    [InlineData("diff-dlm-end", 0x2000, 0x1000, 3, 0x7000)]
    public void HeaderRuleSharesTheResolvedPosition(string kind, uint dlmStart, uint dlmSize, byte count, int expectedBackup)
    {
        FirmwareFamilyResolutionDefinition family = Family(kind);
        byte[] image = Image(dlmStart, dlmSize, count);
        WriteBackup(image, expectedBackup);
        FirmwareMapResolutionInputs inputs = Inputs(image);

        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap map = Assert.IsType<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>(
            family.ResolveMapWithinForProfile(inputs, new HashSet<string> { "map" }, new HashSet<string> { "backup" }).ResolvedMap);
        FirmwareMetadataLocatorOutcome outcome = Assert.Single(map.ResolvedMetadataStructures).LocatorOutcome;

        Assert.Equal(expectedBackup, outcome.ResolvedRange.Range.Start);
        Assert.Same(outcome.EndFlag, map.NvtEndFlagResolution.EndFlag);
        Assert.Equal(expectedBackup + 0xFFC, FirmwareNvtEndFlag.Locate(image, map.NvtEndFlagResolution, out int markers, out bool fallback));
        Assert.Equal(1, markers);
        Assert.False(fallback);
        Assert.Equal(FirmwareNvtEndFlagResolution.Unresolved, family.ResolveNvtEndFlag("map"));
    }

    /// <summary>A missing or truncated header and invalid active extent cannot authorize even a valid fallback marker.</summary>
    [Theory]
    [InlineData(16, 0x2000, 0x1000, 2)]
    [InlineData(65536, 0x2000, 0x1000, 0)]
    [InlineData(65536, 0xF000, 0x2000, 1)]
    [InlineData(65536, 0xE000, 0x1800, 1)]
    [InlineData(65536, 0x2000, 0x1000, 255)]
    [InlineData(65536, 0x2000, 0, 1)]
    [InlineData(65536, 0x2000, uint.MaxValue, 1)]
    public void UnavailableRuleInputsRejectBackup(int length, uint start, uint size, byte count)
    {
        byte[] image = Image(start, size, count);
        WriteBackup(image, 0x3000);

        FirmwareMetadataStructureResolution result = Family().ResolveMetadataStructure("map", "backup", Inputs(image[..length]));

        Assert.Equal(FirmwareMetadataStructureResolutionStatus.Rejected, result.Status);
        Assert.Null(result.Resolved);
    }

    /// <summary>Missing captures leave Backup pending rather than selecting a marker.</summary>
    [Fact]
    public void MissingArtifactLeavesBackupPending()
    {
        FirmwareMetadataStructureResolution result = Family().ResolveMetadataStructure("map", "backup",
            new FirmwareMapResolutionInputs("NT00001", "standard", 65536, null, []));

        Assert.Equal(FirmwareMetadataStructureResolutionStatus.Pending, result.Status);
    }

    /// <summary>Each bank uses its own header and local coordinates without rewriting either captured header.</summary>
    [Fact]
    public void BanksResolveIndependently()
    {
        FirmwareFamilyResolutionDefinition family = Family("dlm-end");
        byte[] a = Image(0x2000, 0x1000, 1);
        byte[] b = Image(0x2000, 0x2000, 1);
        WriteBackup(a, 0x3000);
        WriteBackup(b, 0x4000);
        byte[] aHeader = a[..17];
        byte[] bHeader = b[..17];

        FirmwareMetadataStructureResolution first = family.ResolveMetadataStructure("map", "backup", Inputs(a));
        FirmwareMetadataStructureResolution second = family.ResolveMetadataStructure("map", "backup", Inputs(b));

        Assert.Equal(0x3000, first.Resolved!.LocatorOutcome.ResolvedRange.Range.Start);
        Assert.Equal(0x4000, second.Resolved!.LocatorOutcome.ResolvedRange.Range.Start);
        Assert.Equal(aHeader, a[..17]);
        Assert.Equal(bHeader, b[..17]);
    }

    /// <summary>Moved-marker evidence preserves the computed canonical position and the existing read-only fallback flag.</summary>
    [Fact]
    public void MovedMarkerRetainsFallbackEvidence()
    {
        byte[] image = Image(0x2000, 0x1000, 1);
        WriteBackup(image, 0x4000);

        FirmwareMetadataStructureResolution result = Family().ResolveMetadataStructure("map", "backup", Inputs(image));

        Assert.Equal(0x4000, result.Resolved!.LocatorOutcome.ResolvedRange.Range.Start);
        Assert.Equal(0x3FFC, result.Resolved.LocatorOutcome.EndFlag!.Position.Range.Start);
        Assert.True(result.Resolved.LocatorOutcome.UsesNvtEndFlagFallback);
    }

    /// <summary>Multiple Backup readers reuse the same computed declaration within one capture.</summary>
    [Fact]
    public void BackupReadersShareOneResolvedEndFlag()
    {
        FirmwareFamilyDocument document = IcMetadataEnvelopeAdmission.ReadFamily(Json("dlm-end"), new SourceMark(1, 1));
        FirmwareMetadataSetDocument set = Assert.Single(document.MetadataSets);
        FirmwareMetadataStructureDocument backup = set.Structures[1];
        document = document with { MetadataSets = [set with { Structures = [.. set.Structures, backup with { StructureId = "backup-copy" }] }] };
        FirmwareFamilyResolutionDefinition family = FirmwareFamilyResolutionNormalizer.Normalize(document, Hash);
        byte[] image = Image(0x2000, 0x1000, 1);
        WriteBackup(image, 0x3000);

        IReadOnlyList<FirmwareMetadataStructureResolution> results = family.ResolveMetadataStructures(
            "map", ["backup", "backup-copy"], Inputs(image));

        Assert.NotNull(results[0].Resolved);
        Assert.Same(results[0].Resolved!.LocatorOutcome.EndFlag, results[1].Resolved!.LocatorOutcome.EndFlag);
    }

    /// <summary>Invalid declarations fail normalization, including a count that would depend on unlocated Backup.</summary>
    [Theory]
    [InlineData("diff-dlm-end", "\"chipCountStructureId\":\"header\"", "\"chipCountStructureId\":\"backup\"")]
    [InlineData("diff-dlm-end", "\"diffSizeFieldId\":\"diff-size\"", "\"diffSizeFieldId\":\"missing\"")]
    [InlineData("unknown", "\"dlmStartFieldId\":\"dlm-start\"", "\"dlmStartFieldId\":\"dlm-start\"")]
    public void InvalidDeclarationIsRejected(string kind, string before, string after)
    {
        string json = Json(kind).Replace(before, after, StringComparison.Ordinal);
        FirmwareFamilyDocument document = IcMetadataEnvelopeAdmission.ReadFamily(json, new SourceMark(1, 1));

        _ = Assert.Throws<FirmwareFamilyNormalizationException>(() => FirmwareFamilyResolutionNormalizer.Normalize(document, Hash));
    }

    private static FirmwareFamilyResolutionDefinition Family(string kind = "diff-dlm-end")
    {
        return FirmwareFamilyResolutionNormalizer.Normalize(
            IcMetadataEnvelopeAdmission.ReadFamily(Json(kind), new SourceMark(1, 1)), Hash);
    }

    private static string Json(string kind)
    {
        string diff = kind == "dlm-end" ? "" : """
            ,"diffStartFieldId":"diff-start","diffSizeFieldId":"diff-size","chipCountStructureId":"header","chipCountFieldId":"count"
            """;
        string rule = "{\"kind\":\"" + kind + "\",\"headerStructureId\":\"header\",\"dlmStartFieldId\":\"dlm-start\",\"dlmSizeFieldId\":\"dlm-size\"" + diff + "}";
        return Document.Replace("RULE", rule, StringComparison.Ordinal);
    }

    private static FirmwareMapResolutionInputs Inputs(byte[] image)
    {
        return new FirmwareMapResolutionInputs("NT00001", "standard", 65536, null, [new FirmwareArtifactPayload("tp", image)]);
    }

    private static byte[] Image(uint dlmStart, uint dlmSize, byte count)
    {
        byte[] image = new byte[65536];
        BinaryPrimitives.WriteUInt32LittleEndian(image, dlmStart);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(4), dlmSize);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(8), 0x4000);
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(12), 0x1800);
        image[16] = count;
        return image;
    }

    private static void WriteBackup(byte[] image, int start)
    {
        FirmwareNvtEndFlag.MarkerBytes.CopyTo(image.AsSpan(start + 0xFFC));
        image[start + 1] = 0xFF;
        image[start + 0x17] = 1;
    }
}
