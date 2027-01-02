// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Security.Cryptography;

namespace NvtFwCombiner.Domain;

/// <summary>Canonical SHA-256 byte hashing and lowercase text validation.</summary>
public static partial class CanonicalSha256
{
    private static readonly HashAlgorithmName _algorithm = HashAlgorithmName.SHA256;

    /// <summary>Computes the canonical lowercase SHA-256 of the exact supplied bytes.</summary>
    public static string Compute(ReadOnlySpan<byte> bytes)
    {
        return Text(CryptographicOperations.HashData(_algorithm, bytes));
    }

    /// <summary>
    /// Computes the same digest over a stream, from its current position to its end, in bounded reads.
    /// The stream is left at its end and stays open.
    /// </summary>
    public static string Compute(Stream source)
    {
        return Text(CryptographicOperations.HashData(_algorithm, source));
    }

    private static string Text(byte[] digest)
    {
        return Convert.ToHexStringLower(digest);
    }
}
