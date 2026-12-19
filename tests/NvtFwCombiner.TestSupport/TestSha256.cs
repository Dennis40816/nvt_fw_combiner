// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Security.Cryptography;

namespace NvtFwCombiner.TestSupport;

/// <summary>Computes independent lowercase SHA-256 expectations for tests.</summary>
public static class TestSha256
{
    /// <summary>Hashes the supplied bytes as lowercase hexadecimal.</summary>
    public static string Compute(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }
}
