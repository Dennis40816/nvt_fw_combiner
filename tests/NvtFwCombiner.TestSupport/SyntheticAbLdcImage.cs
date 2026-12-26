// Copyright (c) 2026. All rights reserved.

using System.Buffers.Binary;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.TestSupport;

/// <summary>
/// The synthetic NT51951 AB 1024k common-format expectation, built from the inputs and the declared ranges
/// alone and never from a product output. It is not Golden evidence.
/// </summary>
public static class SyntheticAbLdcImage
{
    /// <summary>The complete AB image length.</summary>
    public const int Length = 0x100000;

    /// <summary>
    /// The three TP-B header words that the external Combiner may write, as declared by
    /// <c>ab-merge.combine.take-back-from-b</c> in <c>profiles/ic-targets/nt51951.target.yaml</c>.
    /// </summary>
    public static IReadOnlyList<ByteRange> CombinerHeaderWords { get; } =
        [new(0x8A100, 4), new(0x8A110, 4), new(0x8A130, 4)];

    /// <summary>The ADR 0090 primary LDC windows for one TP IC count, shared by Standard and AB Merge.</summary>
    public static IReadOnlyList<ByteRange> LdcPrimaryWindows(int count)
    {
        return count == 1 ? [new(0x41000, 0x1000), new(0x43000, 0x1B000)] : [new(0x41000, 0x1D000)];
    }

    /// <summary>The ADR 0090 AB LDC windows for one TP IC count, primary first and then the backups.</summary>
    public static IReadOnlyList<ByteRange> LdcWindows(int count)
    {
        return [.. LdcPrimaryWindows(count), new(0xC0000, 0x18000), new(0xDF000, 0x2000)];
    }

    /// <summary>Copies the Combiner header words of a built image into an expectation.</summary>
    public static void CopyCombinerHeaderWords(byte[] built, byte[] expected)
    {
        foreach (ByteRange word in CombinerHeaderWords)
        {
            built.AsSpan(checked((int)word.Start), checked((int)word.Length))
                .CopyTo(expected.AsSpan(checked((int)word.Start)));
        }
    }

    /// <summary>
    /// A synthetic LDC with one fill byte per 4 KiB page. The pages of the primary windows and of the backup
    /// windows use disjoint fill values, so a backup window pasted from a primary source shows.
    /// </summary>
    public static byte[] CreateLdc(int length)
    {
        byte[] ldc = new byte[length];
        for (int page = 0; page < ldc.Length; page += 0x1000)
        {
            ldc.AsSpan(page, Math.Min(0x1000, ldc.Length - page)).Fill(checked((byte)(0x80 | (((page >> 12) & 0x7F) ^ (((page >> 19) & 1) << 6)))));
        }

        return ldc;
    }

    /// <summary>
    /// Gives a synthetic TP its own fill in two areas that hold no configuration, and in the relocated
    /// word, so a wrong source or offset shows.
    /// </summary>
    public static byte[] MarkTp(byte[] tp, byte fill)
    {
        ArgumentNullException.ThrowIfNull(tp);
        tp.AsSpan(0x10000, 0x10000).Fill(fill);
        tp.AsSpan(0x30000, 0x5000).Fill(fill);
        tp[0xA120] = fill;
        return tp;
    }

    /// <summary>
    /// The DP AB image or <c>0xFF</c>, then TP-A <c>[0xA000, 0x37000)</c>, then TP-B at
    /// <c>[0x8A000, 0xB7000)</c> with its <c>u32le</c> word at TP offset <c>0xA120</c> relocated by the
    /// <c>0x80000</c> bank offset (rules/ab-merge.nt51951.yaml), then the selected LDC windows. The Combiner
    /// header words keep the TP-B input bytes.
    /// </summary>
    public static byte[] Assemble(byte[]? dp, byte[] tpA, byte[] tpB, byte[]? ldc, int count)
    {
        ArgumentNullException.ThrowIfNull(tpA);
        ArgumentNullException.ThrowIfNull(tpB);
        byte[] expected = new byte[Length];
        if (dp is null)
        {
            Array.Fill(expected, (byte)0xFF);
        }
        else
        {
            ArgumentOutOfRangeException.ThrowIfNotEqual(dp.Length, Length);
            dp.CopyTo(expected, 0);
        }

        tpA.AsSpan(0xA000, 0x2D000).CopyTo(expected.AsSpan(0xA000));
        tpB.AsSpan(0xA000, 0x2D000).CopyTo(expected.AsSpan(0x8A000));
        uint relocated = BinaryPrimitives.ReadUInt32LittleEndian(tpB.AsSpan(0xA120)) + 0x80000;
        BinaryPrimitives.WriteUInt32LittleEndian(expected.AsSpan(0x8A120), relocated);
        if (ldc is not null)
        {
            foreach (ByteRange window in LdcWindows(count))
            {
                ldc.AsSpan(checked((int)window.Start), checked((int)window.Length))
                    .CopyTo(expected.AsSpan(checked((int)window.Start)));
            }
        }

        return expected;
    }
}
