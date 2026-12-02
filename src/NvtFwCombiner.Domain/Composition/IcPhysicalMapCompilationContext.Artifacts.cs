// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

/// <summary>Exact captured input identities retained by the IC physical context.</summary>
public sealed partial class IcPhysicalMapCompilationContext
{
    /// <summary>Exact immutable captured inputs; lengths alone never bind reference contents.</summary>
    public IReadOnlyList<FirmwareArtifactIdentity> CapturedArtifacts { get; }

    private static System.Collections.ObjectModel.ReadOnlyCollection<FirmwareArtifactIdentity> SnapshotCapturedArtifacts(IEnumerable<FirmwareArtifactIdentity> artifacts)
    {
        FirmwareArtifactIdentity[] snapshot = ImmutableReferenceSnapshot.CreateUnique(artifacts,
            static artifact => artifact.ArtifactId, "Captured artifact identities must be unique.",
            "Captured artifact identities must be unique.", StringComparer.Ordinal);
        Array.Sort(snapshot, static (left, right) => StringComparer.Ordinal.Compare(left.ArtifactId, right.ArtifactId));
        return Array.AsReadOnly(snapshot);
    }
}
