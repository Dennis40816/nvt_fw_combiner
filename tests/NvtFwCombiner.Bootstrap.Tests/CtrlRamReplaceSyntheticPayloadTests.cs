// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Buffers.Binary;
using System.Text.Json;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// Proves that each CtrlRAM file the user selects reaches the output. The owner CtrlRAM files already sit in the
/// owner image that serves as Base, so only made-up files can show a slot that is silently ignored. These tests
/// are synthetic and are not Golden evidence. The CRC words are calculated here, not read from the output.
/// </summary>
public sealed class CtrlRamReplaceSyntheticPayloadTests
{
    private const string Normal = "Normal_Ctrlram.bin";
    private const string Mp = "MP_Ctrlram.bin";
    private const string Vn = "VN_Ctrlram.bin";
    private const string Nf = "NF_Ctrlram.bin";
    private const string Diff = "DiffDLM.bin";
    private const string FlashBase = "expected-final-output";
    private const string TpBase = "standard-merge-tp-input";

    // Flash header words of these two ICs. Each formula is checked against the owner image before it is used.
    private const int HeaderLength = 0x100;
    private const int DataStartField = 0x0C;
    private const int DataLengthMinusOneField = 0x14;
    private const int DataCrcWord = 0x1C;
    private const int NormalStartField = 0x48;
    private const int NormalCrcWord = 0x4C;
    private const int MpStartField = 0x58;
    private const int MpCrcWord = 0x5C;
    private const int HeaderCrcWord = 0xFC;

    // Which part of each owner file the postbuild takes. NT51923 and NT51926 FW 2.0.0 use the lengths that
    // Nt51923CtrlRamFw141EvidenceTests and Nt51926CtrlRamFw200GoldenTests lock as Combiner arguments. NT51926
    // FW 1.4.1 uses the arguments recorded in the case.json of nt51926-fw141-cascade2-auto-prj-597-20260717.
    // Destinations are not listed: they are found in the owner image.
    private static readonly Dictionary<string, Segment[]> ReviewedSegments = new(StringComparer.Ordinal)
    {
        ["nt51923-fw141"] =
        [
            new(Normal, 0, 0x3800), new(Mp, 0, 0x2800), new(Vn, 0, 0x1660), new(Nf, 0, 0x44B0),
            new(Diff, 0, 0xC00), new(Diff, 0x1400, 0xC00),
        ],
        ["nt51926-fw141"] =
            [new(Normal, 0, 0x2C00), new(Mp, 0, 0x2400), new(Vn, 0, 0x1660), new(Nf, 0, 0x2DD0), new(Diff, 0, 0x2800)],
        ["nt51926-fw200"] =
            [new(Normal, 0, 0x2C00), new(Mp, 0, 0x2400), new(Vn, 0, 0x149E), new(Nf, 0, 0x2DD0), new(Diff, 0, 0x2800)],
    };

    /// <summary>Each made-up slot file lands where the owner file of that slot sits in the owner image.</summary>
    [Theory]
    [InlineData("NT51923", "single", "nt51923-fw141", "nt51923-fw141-single-auto-prj-662-20260717", FlashBase)]
    [InlineData("NT51923", "single", "nt51923-fw141", "nt51923-fw141-single-auto-prj-662-20260717", TpBase)]
    [InlineData("NT51923", "cascade", "nt51923-fw141", "nt51923-fw141-cascade3-auto-prj-734-20260717", FlashBase)]
    [InlineData("NT51923", "cascade", "nt51923-fw141", "nt51923-fw141-cascade3-auto-prj-734-20260717", TpBase)]
    [InlineData("NT51926", "single", "nt51926-fw141", "nt51926-fw141-single-auto-prj-747-20260717", FlashBase)]
    [InlineData("NT51926", "single", "nt51926-fw141", "nt51926-fw141-single-auto-prj-747-20260717", TpBase)]
    [InlineData("NT51926", "cascade", "nt51926-fw141", "nt51926-fw141-cascade2-auto-prj-597-20260717", FlashBase)]
    [InlineData("NT51926", "cascade", "nt51926-fw141", "nt51926-fw141-cascade2-auto-prj-597-20260717", TpBase)]
    [InlineData("NT51926", "single", "nt51926-fw200", "nt51926-fw200-single-auto-prj-597-20260718", FlashBase)]
    [InlineData("NT51926", "single", "nt51926-fw200", "nt51926-fw200-single-auto-prj-597-20260718", TpBase)]
    [InlineData("NT51926", "cascade", "nt51926-fw200", "nt51926-fw200-cascade3-auto-prj-597-20260718", FlashBase)]
    [InlineData("NT51926", "cascade", "nt51926-fw200", "nt51926-fw200-cascade3-auto-prj-597-20260718", TpBase)]
    public async Task EverySlotFileReachesItsOwnerPositionAsync(
        string icId, string number, string layout, string caseId, string baseRole)
    {
        Assert.True(OperatingSystem.IsWindows(), "The registered legacy Combiner requires the Windows host gate.");
        (byte[] ownerImage, Dictionary<string, byte[]> ownerFiles, string basePath) = ReadOwnerCase(caseId, baseRole);
        Segment[] segments = [.. ReviewedSegments[layout].Where(segment => number != "single" || segment.FileName != Diff)];

        using var workspace = TempWorkspace.Create("nfc-ctrlram-synthetic");
        Dictionary<string, byte[]> synthetic = segments.Select(static segment => segment.FileName).Distinct()
            .ToDictionary(static name => name,
                name => SyntheticPayload.Create(ownerFiles[name].Length, caseId + "/" + name),
                StringComparer.Ordinal);
        var slotPaths = synthetic.ToDictionary(
            static pair => SlotId(pair.Key), pair => workspace.Write(pair.Key, pair.Value), StringComparer.Ordinal);
        slotPaths[CompositionSlotIds.ReplaceBase] = basePath;

        byte[] expected = File.ReadAllBytes(basePath);
        foreach (Segment segment in segments)
        {
            int destination = OnlyPosition(ownerImage, ownerFiles[segment.FileName].AsSpan(segment.Offset, segment.Length));
            synthetic[segment.FileName].AsSpan(segment.Offset, segment.Length).CopyTo(expected.AsSpan(destination));
        }

        AssertHeaderFormulasHoldFor(ownerImage);
        WritePostbuildCrcWords(expected, HeaderCopyPosition(ownerImage));

        string outputPath = workspace.PathFor("synthetic-output.bin");
        CompositionRunResult result = await CtrlRamReplaceTestSupport.RunAsync(BootstrapTestHost.Canonical,
            icId,
            number,
            ExperienceIds.CtrlRamReplace,
            slotPaths,
            build: true,
            TestContext.Current.CancellationToken,
            outputPath);

        Assert.True(result.Succeeded, CompositionExecutionTestSupport.FormatIssues(result.Report.Issues));
        byte[] actual = File.ReadAllBytes(outputPath);
        Assert.Equal(expected.Length, actual.Length);
        string differences = DifferentRanges(expected, actual);
        Assert.True(differences.Length == 0, "Differs at " + differences);
    }

    private static (byte[] OwnerImage, Dictionary<string, byte[]> Files, string BasePath) ReadOwnerCase(
        string caseId, string baseRole)
    {
        JsonElement[] artifacts = [.. CanonicalGoldenTestData.LoadDirectCase("ctrlram-replace", caseId)
            .GetProperty("artifacts").EnumerateArray()];
        Dictionary<string, byte[]> files = artifacts.Where(static artifact => Role(artifact) == "ctrlram-postbuild-input")
            .ToDictionary(static artifact => artifact.GetProperty("originalFileName").GetString()!,
                static artifact => File.ReadAllBytes(PathOf(artifact)),
                StringComparer.Ordinal);
        byte[] ownerImage = File.ReadAllBytes(PathOf(artifacts.Single(static artifact => Role(artifact) == FlashBase)));
        return (ownerImage, files, PathOf(artifacts.Single(artifact => Role(artifact) == baseRole)));

        static string Role(JsonElement artifact)
        {
            return artifact.GetProperty("sourceRole").GetString()!;
        }

        static string PathOf(JsonElement artifact)
        {
            return RepositoryPaths.ManifestPath(CanonicalGoldenTestData.Root, artifact);
        }
    }

    private static int OnlyPosition(ReadOnlySpan<byte> image, ReadOnlySpan<byte> payload)
    {
        int first = image.IndexOf(payload);
        Assert.True(first >= 0, "The owner payload is not in the owner image.");
        Assert.True(image[(first + 1)..].IndexOf(payload) < 0, "The owner payload occurs more than once.");
        return first;
    }

    private static void AssertHeaderFormulasHoldFor(byte[] ownerImage)
    {
        GoldenAssert.AssertValueEqualsGolden(Word(ownerImage, DataCrcWord), DataCrc(ownerImage));
        GoldenAssert.AssertValueEqualsGolden(Word(ownerImage, NormalCrcWord), FirstByteCrc(ownerImage, NormalStartField));
        GoldenAssert.AssertValueEqualsGolden(Word(ownerImage, MpCrcWord), FirstByteCrc(ownerImage, MpStartField));
        GoldenAssert.AssertValueEqualsGolden(Word(ownerImage, HeaderCrcWord), HeaderCrc(ownerImage));
    }

    // The postbuild runs the Combiner twice. Each run first copies the header to its second place and then
    // recalculates the CRC words, so the copy holds the header of the run before it.
    private static void WritePostbuildCrcWords(byte[] image, int headerCopy)
    {
        for (int run = 0; run < 2; run++)
        {
            image.AsSpan(0, HeaderLength).CopyTo(image.AsSpan(headerCopy));
            SetWord(image, NormalCrcWord, FirstByteCrc(image, NormalStartField));
            SetWord(image, MpCrcWord, FirstByteCrc(image, MpStartField));
            SetWord(image, DataCrcWord, DataCrc(image));
            SetWord(image, HeaderCrcWord, HeaderCrc(image));
        }
    }

    // The header starts with fields that no CRC changes, so its copy is found by those bytes.
    private static int HeaderCopyPosition(byte[] ownerImage)
    {
        return HeaderLength + OnlyPosition(ownerImage.AsSpan(HeaderLength), ownerImage.AsSpan(0, 0x18));
    }

    private static uint DataCrc(byte[] image)
    {
        return AbMergeGoldenRegressionTests.CalculateCrc32Mpeg2(image.AsSpan(
            checked((int)Word(image, DataStartField)), checked((int)Word(image, DataLengthMinusOneField) + 1)));
    }

    // These headers give a CtrlRAM CRC word a one-byte length.
    private static uint FirstByteCrc(byte[] image, int startField)
    {
        return AbMergeGoldenRegressionTests.CalculateCrc32Mpeg2(image.AsSpan(checked((int)Word(image, startField)), 1));
    }

    private static uint HeaderCrc(byte[] image)
    {
        return AbMergeGoldenRegressionTests.CalculateCrc32Mpeg2(image.AsSpan(0, HeaderCrcWord));
    }

    private static uint Word(byte[] image, int offset)
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(offset, sizeof(uint)));
    }

    private static void SetWord(byte[] image, int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(image.AsSpan(offset, sizeof(uint)), value);
    }

    private static string SlotId(string fileName)
    {
        return fileName switch
        {
            Normal => "replace-ctrlram-normal",
            Mp => "replace-ctrlram-mp",
            Vn => "replace-ctrlram-vn",
            Nf => "replace-ctrlram-nf",
            Diff => "replace-ctrlram-diff",
            _ => throw new ArgumentOutOfRangeException(nameof(fileName), fileName, "No slot for this file."),
        };
    }

    // Offsets and lengths only: firmware bytes must never reach a public log.
    private static string DifferentRanges(byte[] expected, byte[] actual)
    {
        List<string> ranges = [];
        for (int index = 0; index < expected.Length; index++)
        {
            if (expected[index] == actual[index])
            {
                continue;
            }

            int start = index;
            while (index + 1 < expected.Length && expected[index + 1] != actual[index + 1])
            {
                index++;
            }

            ranges.Add(FormattableString.Invariant($"0x{start:X}+0x{index - start + 1:X}"));
        }

        return string.Join(" ", ranges);
    }

    private sealed record Segment(string FileName, int Offset, int Length);
}
