// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.TestSupport;

/// <summary>Independent expectation for the NT51919/NT51929/NT51932 A code only file.</summary>
public static class AFlashCodeByteOracle
{
    /// <summary>Copies the A bank of a finished AB output, then fills the customer region [0x6000, 0x7000).</summary>
    public static byte[] Create(byte[] abOutput, byte fill = 0xFF)
    {
        ArgumentNullException.ThrowIfNull(abOutput);
        byte[] expected = abOutput[..0x40000];
        expected.AsSpan(0x6000, 0x1000).Fill(fill);
        return expected;
    }
}
