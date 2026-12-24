// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Buffers.Binary;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests;

/// <summary>
/// What the postbuild does to a CtrlRAM Replace image, written out in test code: the file parts, the copies and the
/// CRC words. Nothing is read from the product at run time. The addresses and lengths are the postbuild tool
/// arguments that the evidence tests lock, except the backup table in <see cref="Fw200Cascade"/>. Before a test relies on them, <see cref="AssertOwnerImageAgrees"/> checks
/// the file positions (except one marked below) and the CRC words against the owner image. It checks a block copy
/// only over the leading bytes given as unchanged, which is none for the NT51927 two- and three-chip copies. The
/// header copies change between the two CRC runs, so the model repeats the order of the runs.
/// </summary>
internal static class CtrlRamPostbuildModel
{
    internal const string Normal = "replace-ctrlram-normal";
    internal const string Mp = "replace-ctrlram-mp";
    internal const string Vn = "replace-ctrlram-vn";
    internal const string Nf = "replace-ctrlram-nf";
    internal const string Diff = "replace-ctrlram-diff";
    internal const string NormalMaster = "replace-ctrlram-normal-master";
    internal const string MpMaster = "replace-ctrlram-mp-master";
    internal const string NormalRight = "replace-ctrlram-normal-slave-r";
    internal const string MpRight = "replace-ctrlram-mp-slave-r";
    internal const string NormalLeft = "replace-ctrlram-normal-slave-l";
    internal const string MpLeft = "replace-ctrlram-mp-slave-l";

    // A part without a destination is placed where its owner payload occurs, and it must occur exactly once.
    private const int FindInOwnerImage = -1;

    internal static Step[] Layout(string name)
    {
        return name switch
        {
            "nt51923-fw141" => Fw141(
                [
                    Found(Normal, 0, 0x3800), Found(Mp, 0, 0x2800), Found(Vn, 0, 0x1660), Found(Nf, 0, 0x44B0),
                    Found(Diff, 0, 0xC00), Found(Diff, 0x1400, 0xC00),
                ]),
            "nt51926-fw141" => Fw141(
                [
                    Found(Normal, 0, 0x2C00), Found(Mp, 0, 0x2400), Found(Vn, 0, 0x1660), Found(Nf, 0, 0x2DD0),
                    Found(Diff, 0, 0x2800),
                ]),
            "nt51926-fw200" => Fw141(
                [
                    Found(Normal, 0, 0x2C00), Found(Mp, 0, 0x2400), Found(Vn, 0, 0x149E), Found(Nf, 0, 0x2DD0),
                    Found(Diff, 0, 0x2800),
                ]),
            "nt51927-single" => Nt51927Single(),
            "nt51927-twochip" => Nt51927TwoChip(),
            "nt51927-threechip" => Nt51927ThreeChip(),
            "nt51929-fw200" => Fw200At7000(
                [Part(Normal, 0, 0x21B90, 0x4A00), Part(Vn, 0, 0x26590, 0x1960), Part(Nf, 0, 0x1FC00, 0x1F90)],
                diffCrcWords: [],

                // NT51929 keeps a backup of the block at 0x1F200, which holds the start of NF. Its last four bytes are the
                // end flag.
                new BlockCopy(0x1F200, 0x2E000, 0xFFC, 0xFFC)),
            "nt51932-fw200-three" => Fw200Cascade(3, vn: true),
            "nt51932-fw200-four" => Fw200Cascade(4, vn: false),
            "nt51950-fw200" => Fw200AtA000(
                [Part(Normal, 0, 0x25610, 0x5C00), Part(Vn, 0, 0x2B210, 0x20FC), Part(Nf, 0, 0x22C00, 0x2A10)]),
            "nt51951-fw1x-cascade" => Fw200AtA000(
                [Part(Normal, 0, 0x25610, 0x5C00), Part(Vn, 0, 0x2B210, 0x20FC), Part(Diff, 0, 0x33200, 0x910)]),
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown layout."),
        };
    }

    internal static Step[] WithoutSlot(IEnumerable<Step> steps, string slot)
    {
        return [.. steps.Where(step => step is not FilePart part || part.Slot != slot)];
    }

    internal static string[] Slots(IEnumerable<Step> steps)
    {
        return [.. steps.OfType<FilePart>().Select(static part => part.Slot).Distinct(StringComparer.Ordinal)];
    }

    /// <summary>Fixes every found destination and proves the model agrees with the owner image.</summary>
    internal static Step[] AssertOwnerImageAgrees(
        byte[] ownerImage, IReadOnlyDictionary<string, byte[]> ownerFiles, IReadOnlyList<Step> steps)
    {
        var resolved = new List<Step>(steps.Count);
        foreach (Step step in steps)
        {
            switch (step)
            {
                case FilePart part:
                    ReadOnlySpan<byte> payload = Payload(ownerFiles[part.Slot], part);
                    if (part.Destination == FindInOwnerImage)
                    {
                        resolved.Add(part with { Destination = OnlyPosition(ownerImage, payload) });
                        continue;
                    }

                    Assert.True(
                        !part.OwnerImageHoldsIt || ownerImage.AsSpan(part.Destination, payload.Length).SequenceEqual(payload),
                        FormattableString.Invariant($"The owner {part.Slot} payload is not at 0x{part.Destination:X}."));
                    break;
                case BlockCopy copy when copy.Destination == FindInOwnerImage:
                    // The header starts with fields that no CRC changes, so its copy is found by those bytes.
                    resolved.Add(copy with
                    {
                        Destination = copy.Source + copy.Length +
                            OnlyPosition(ownerImage.AsSpan(copy.Source + copy.Length), ownerImage.AsSpan(copy.Source, 0x18)),
                    });
                    continue;
                case BlockCopy copy:
                    Assert.True(
                        ownerImage.AsSpan(copy.Destination, copy.Unchanged)
                            .SequenceEqual(ownerImage.AsSpan(copy.Source, copy.Unchanged)),
                        FormattableString.Invariant($"0x{copy.Destination:X} is not a copy of 0x{copy.Source:X}."));
                    break;
                case CrcRun run:
                    foreach (CrcWord word in run.Words)
                    {
                        GoldenAssert.AssertValueEqualsGolden(
                            Word(ownerImage, word.Target), Crc(ownerImage, word, run.SwapWords));
                    }

                    break;
                default:
                    break;
            }

            resolved.Add(step);
        }

        return [.. resolved];
    }

    /// <summary>Returns the image the postbuild would produce from <paramref name="baseImage"/> and these files.</summary>
    internal static byte[] Apply(
        byte[] baseImage, IReadOnlyDictionary<string, byte[]> files, IEnumerable<Step> steps)
    {
        byte[] image = [.. baseImage];
        foreach (Step step in steps)
        {
            switch (step)
            {
                case FilePart part:
                    Payload(files[part.Slot], part).CopyTo(image.AsSpan(part.Destination));
                    break;
                case BlockCopy copy:
                    image.AsSpan(copy.Source, copy.Length).CopyTo(image.AsSpan(copy.Destination));
                    break;
                case CrcRun run:
                    foreach (CrcWord word in run.Words)
                    {
                        BinaryPrimitives.WriteUInt32LittleEndian(
                            image.AsSpan(word.Target, sizeof(uint)), Crc(image, word, run.SwapWords));
                    }

                    break;
                default:
                    throw new InvalidOperationException("Unknown postbuild step.");
            }
        }

        return image;
    }

    // These headers give a CtrlRAM CRC word of NT51923 and NT51926 a one-byte length.
    private static Step[] Fw141(FilePart[] parts)
    {
        var run = new CrcRun(
            [FirstByte(0x4C, 0x48), FirstByte(0x5C, 0x58), Described(0x1C, 0x0C, 0x14), Range(0xFC, 0, 0xFC)],
            SwapWords: false);
        BlockCopy copy = new(0, FindInOwnerImage, 0x100, 0x18);
        return [.. parts, copy, run, copy, run];
    }

    private static Step[] Fw200At7000(Step[] parts, CrcWord[] diffCrcWords, params Step[] backups)
    {
        var run = new CrcRun(
            [
                Described(0x710C, 0x7164, 0x7108), Described(0x7118, 0x7038, 0x7114), .. diffCrcWords,
                Range(0x7100, 0x7104, 0x7128),
            ],
            SwapWords: false);
        BlockCopy copy = new(0x7000, 0x27EF0, 0x200, 0x100);
        return [.. parts, .. backups, copy, run, copy, run];
    }

    /// <summary>
    /// The NT51929 family cascade: one DiffDLM record for each chip after the first, 0x1400 bytes apart. A cascade has
    /// no NF slot, so the Base keeps its NF. The postbuild copies the FW config block to a backup place that depends on
    /// the chip count. The three- and four-chip owner images check the first three records and their own two places.
    /// The other places are copied from the NT51929 profile, and records four to seven and their CRC words continue the
    /// same step.
    /// </summary>
    internal static Step[] Fw200Cascade(int chipCount, bool vn)
    {
        List<Step> parts = [Part(Normal, 0, 0x21B90, 0x4A00)];
        List<CrcWord> words = [Described(0x7128, 0x716C, 0x7120)];
        for (int record = 0; record < chipCount - 1; record++)
        {
            int start = 0x2D100 + (record * 0x1400);
            parts.Add(Part(Diff, record * 0x1400, start, 0xB90));
            if (record > 0)
            {
                words.Add(Range(0x712C + ((record - 1) * sizeof(uint)), start, start + 0x1400));
            }
        }

        if (vn)
        {
            parts.Add(Part(Vn, 0, 0x26590, 0x1960));
        }

        // The places for 2 to 8 chips.
        int[] backupPlaces = [0x2F000, 0x30000, 0x31000, 0x33000, 0x34000, 0x35000, 0x36000];
        return Fw200At7000(
            [.. parts], [.. words], new BlockCopy(0x1F200, backupPlaces[chipCount - 2], 0xFFC, 0xFFC));
    }

    /// <summary>
    /// The AB stage of NT51950 and NT51951 moves the B Header addresses to bank B and then calculates the CRC word over
    /// them again.
    /// </summary>
    internal static void RecalculateMovedHeaderCrc(byte[] image, int bankStart)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(
            image.AsSpan(bankStart + 0xA130, sizeof(uint)), MovedHeaderCrc(image, bankStart));
    }

    internal static uint MovedHeaderCrc(byte[] image, int bankStart)
    {
        return Crc(image, Range(0, bankStart + 0xA100, bankStart + 0xA130), swapWords: false);
    }

    private static Step[] Fw200AtA000(FilePart[] parts)
    {
        var run = new CrcRun(
            [Described(0xA10C, 0xA100, 0xA108), Described(0xA11C, 0xA038, 0xA118), Range(0xA130, 0xA100, 0xA130)],
            SwapWords: false);
        BlockCopy copy = new(0xA000, 0x2D30C, 0x200, 0x100);
        return [.. parts, copy, run, copy, run];
    }

    private static Step[] Nt51927Single()
    {
        var run = new CrcRun(
            [
                Range(0x21C, 0x200, 0x21C), Described(0x22C, 0x220, 0x228), Described(0x23C, 0x230, 0x238),
                Range(0x24C, 0x220, 0x24C),
            ],
            SwapWords: true);
        return
        [
            Part(NormalMaster, 0, 0x177D0, 0x3000), Part(MpMaster, 0, 0x1A7D0, 0x2400), Part(Vn, 0, 0x1CBD0, 0x1660),
            Part(Nf, 0, 0x16800, 0xFD0),
            new BlockCopy(0x16000, 0x34000, 0x800, 0x800),
            new BlockCopy(0x200, 0x1E230, 0x190, 0x1C),
            new BlockCopy(0, 0x32DC0, 0x460, 0x1C),
            run,
            new BlockCopy(0x200, 0x1E230, 0x190, 0x1C),
            run,
        ];
    }

    private static Step[] Nt51927TwoChip()
    {
        var run = new CrcRun(
            [
                Described(0x22C, 0x220, 0x228), Described(0x23C, 0x230, 0x238), Described(0x25C, 0x250, 0x258),
                Described(0x26C, 0x260, 0x268), Range(0x21C, 0x200, 0x21C), Range(0x24C, 0x220, 0x24C),
                Range(0x27C, 0x250, 0x27C),
            ],
            SwapWords: true);
        return
        [
            Part(NormalMaster, 0, 0x177D0, 0x3000), Part(MpMaster, 0, 0x1A7D0, 0x2400), Part(Vn, 0, 0x1CBD0, 0x1660),
            Part(Nf, 0, 0x16800, 0xFD0),
            new BlockCopy(0x16000, 0x34000, 0x800, 0),
            new BlockCopy(0x200, 0x1E230, 0x190, 0),
            new BlockCopy(0x16000, 0x1F000, 0x9000, 0),
            Part(Nf, 0, 0x1F800, 0x10), Part(Nf, 0xFD0, 0x1F810, 0xFC0), Part(NormalRight, 0, 0x207D0, 0x3000),
            Part(MpRight, 0, 0x237D0, 0x2400), Part(Vn, 0, 0x25BD0, 0x1660),
            new BlockCopy(0, 0x32DC0, 0x460, 0),
            run,
            new BlockCopy(0x200, 0x1E230, 0x190, 0),
            new BlockCopy(0x200, 0x27230, 0x190, 0),
            run,
        ];
    }

    private static Step[] Nt51927ThreeChip()
    {
        var run = new CrcRun(
            [
                Described(0x22C, 0x220, 0x228), Described(0x26C, 0x260, 0x268), Described(0x29C, 0x290, 0x298),
                Described(0x2BC, 0x2B0, 0x2B8), Range(0x21C, 0x200, 0x21C), Range(0x24C, 0x220, 0x24C),
                Range(0x27C, 0x250, 0x27C), Range(0x2AC, 0x280, 0x2AC), Range(0x2DC, 0x2B0, 0x2DC),
            ],
            SwapWords: true);
        return
        [
            Part(Nf, 0, 0x16800, 0x10), Part(Nf, 0xFD0, 0x16810, 0xFC0), Part(NormalMaster, 0, 0x177D0, 0x3000),
            Part(MpMaster, 0, 0x1A7D0, 0x2400),

            // The self-derived owner case holds other VN bytes for the first chip.
            Part(Vn, 0, 0x1CBD0, 0x1660) with { OwnerImageHoldsIt = false },
            new BlockCopy(0x16000, 0x34000, 0x800, 0),
            new BlockCopy(0x200, 0x1E230, 0x190, 0),
            new BlockCopy(0x16000, 0x1F000, 0x9000, 0),
            Part(Nf, 0, 0x1F800, 0x10), Part(Nf, 0x1F90, 0x1F810, 0xFC0), Part(NormalRight, 0, 0x207D0, 0x3000),
            Part(MpRight, 0, 0x237D0, 0x2400), Part(Vn, 0, 0x25BD0, 0x1660),
            new BlockCopy(0x16000, 0x28000, 0x9000, 0),
            Part(Nf, 0, 0x28800, 0xFD0), Part(NormalLeft, 0, 0x297D0, 0x3000), Part(MpLeft, 0, 0x2C7D0, 0x2400),
            Part(Vn, 0, 0x2EBD0, 0x1660),
            new BlockCopy(0, 0x32DC0, 0x460, 0),
            run,
            new BlockCopy(0x200, 0x1E230, 0x190, 0),
            new BlockCopy(0x200, 0x27230, 0x190, 0),
            new BlockCopy(0x200, 0x30230, 0x190, 0),
            run,
        ];
    }

    private static FilePart Part(string slot, int offset, int destination, int length)
    {
        return new FilePart(slot, offset, destination, length);
    }

    private static FilePart Found(string slot, int offset, int length)
    {
        return new FilePart(slot, offset, FindInOwnerImage, length);
    }

    private static CrcWord Range(int target, int start, int endExclusive)
    {
        return new CrcWord(target, CrcSource.Range, start, endExclusive);
    }

    private static CrcWord Described(int target, int startField, int lengthMinusOneField)
    {
        return new CrcWord(target, CrcSource.Described, startField, lengthMinusOneField);
    }

    private static CrcWord FirstByte(int target, int startField)
    {
        return new CrcWord(target, CrcSource.FirstByte, startField, 0);
    }

    // A file shorter than the postbuild length gives only the bytes it has.
    private static ReadOnlySpan<byte> Payload(byte[] file, FilePart part)
    {
        return file.AsSpan(part.Offset, Math.Min(part.Length, file.Length - part.Offset));
    }

    private static int OnlyPosition(ReadOnlySpan<byte> image, ReadOnlySpan<byte> payload)
    {
        int first = image.IndexOf(payload);
        Assert.True(first >= 0, "The owner payload is not in the owner image.");
        Assert.True(image[(first + 1)..].IndexOf(payload) < 0, "The owner payload occurs more than once.");
        return first;
    }

    private static uint Crc(byte[] image, CrcWord word, bool swapWords)
    {
        int start = word.Source == CrcSource.Range ? word.First : checked((int)Word(image, word.First));
        int length = word.Source switch
        {
            CrcSource.Range => word.Second - word.First,
            CrcSource.Described => checked((int)Word(image, word.Second) + 1),
            CrcSource.FirstByte => 1,
            _ => throw new InvalidOperationException("Unknown CRC source."),
        };
        byte[] data = image.AsSpan(start, length).ToArray();
        if (swapWords)
        {
            // The NT51927 family feeds the CRC one little-endian 32-bit word at a time, most significant byte first.
            for (int index = 0; index + 4 <= data.Length; index += 4)
            {
                Array.Reverse(data, index, 4);
            }
        }

        return AbMergeGoldenRegressionTests.CalculateCrc32Mpeg2(data);
    }

    private static uint Word(byte[] image, int offset)
    {
        return BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(offset, sizeof(uint)));
    }

    private enum CrcSource
    {
        Range,
        Described,
        FirstByte,
    }

    internal abstract record Step;

    private sealed record FilePart(string Slot, int Offset, int Destination, int Length) : Step
    {
        internal bool OwnerImageHoldsIt { get; init; } = true;
    }

    // Unchanged: how many leading bytes of the copy the owner image must hold the same as its source.
    private sealed record BlockCopy(int Source, int Destination, int Length, int Unchanged) : Step;

    private sealed record CrcRun(CrcWord[] Words, bool SwapWords) : Step;

    private sealed record CrcWord(int Target, CrcSource Source, int First, int Second);
}
