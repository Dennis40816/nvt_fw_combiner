// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Security.Cryptography;
using System.Text;

namespace NvtFwCombiner.TestSupport;

/// <summary>Builds made-up firmware payloads for tests. They are synthetic data, never Golden evidence.</summary>
public static class SyntheticPayload
{
    private const int BlockLength = 32;

    /// <summary>
    /// Returns deterministic bytes that differ per label and in which no two 16-byte blocks are equal,
    /// so a shifted, swapped or repeated copy changes the image.
    /// </summary>
    public static byte[] Create(int length, string label)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);

        byte[] bytes = new byte[length];
        for (int offset = 0; offset < length; offset += BlockLength)
        {
            byte[] block = SHA256.HashData(Encoding.UTF8.GetBytes(FormattableString.Invariant($"{label}/{offset}")));
            block.AsSpan(0, Math.Min(BlockLength, length - offset)).CopyTo(bytes.AsSpan(offset));
        }

        return bytes;
    }
}
