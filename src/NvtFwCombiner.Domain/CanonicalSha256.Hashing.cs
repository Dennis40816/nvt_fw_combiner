// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Security.Cryptography;

namespace NvtFwCombiner.Domain;

/// <summary>Canonical SHA-256 byte hashing and lowercase text validation.</summary>
public static partial class CanonicalSha256
{
    /// <summary>Computes the canonical lowercase SHA-256 of the exact supplied bytes.</summary>
    public static string Compute(ReadOnlySpan<byte> bytes)
    {
        return Convert.ToHexStringLower(SHA256.HashData(bytes));
    }
}
