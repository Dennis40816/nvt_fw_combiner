using NvtFwCombiner.Domain;

namespace NvtFwCombiner.Application.Metadata;

/// <summary>One immutable full artifact supplied to identity-bound admission.</summary>
public sealed class FirmwareBinInspectionArtifact
{
    private readonly byte[] _bytes;

    /// <summary>Snapshots one artifact and computes its content identity.</summary>
    public FirmwareBinInspectionArtifact(string artifactId, ReadOnlyMemory<byte> bytes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactId);
        if (bytes.IsEmpty)
        {
            throw new ArgumentException("BIN inspection artifacts cannot be empty.", nameof(bytes));
        }

        ArtifactId = artifactId;
        _bytes = bytes.ToArray();
        Sha256 = CanonicalSha256.Compute(_bytes);
    }

    /// <summary>Stable metadata-plan artifact binding id.</summary>
    public string ArtifactId { get; }

    /// <summary>SHA-256 of the complete snapshotted artifact.</summary>
    public string Sha256 { get; }

    /// <summary>Exact snapshotted artifact length.</summary>
    public long LengthBytes => _bytes.LongLength;

    internal ReadOnlySpan<byte> Bytes => _bytes;
}
