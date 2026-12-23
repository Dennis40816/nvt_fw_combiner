// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.TestSupport;

/// <summary>Builds an input footer without the production calculator.</summary>
public static class ChecksumFooter
{
    /// <summary>Appends a BCD instant, method 0, the negated byte sum in little-endian order, and four zero bytes.</summary>
    public static byte[] AppendTo(byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        uint value = unchecked(0u - (uint)payload.Sum(static item => (long)item));
        return [.. payload, 0x20, 0x26, 0x12, 0x11, 0x15, 0x30, 0x00, 0x00,
            (byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24), 0, 0, 0, 0];
    }
}
