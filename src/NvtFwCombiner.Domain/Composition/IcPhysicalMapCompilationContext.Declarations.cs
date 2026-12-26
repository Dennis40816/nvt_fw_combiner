// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class IcPhysicalMapCompilationContext
{
    /// <summary>Exact source-bound metadata declarations supplied by the IC producer.</summary>
    public FirmwareImageMap? MetadataMap { get; }

    /// <inheritdoc/>
    public string? DisplayName { get; }
    /// <inheritdoc/>
    public long CapacityBytes => Geometry.CapacityBytes;
    /// <inheritdoc/>
    public IReadOnlyList<FirmwareResolvedMetadataStructure> ResolvedMetadataStructures { get; }

    private static System.Collections.ObjectModel.ReadOnlyCollection<FirmwareResolvedMetadataStructure> SnapshotResolvedMetadata(string mapId,
        FirmwareMapGeometry geometry, string memberId, string modeId, TopologySelection? topology,
        FirmwareImageMap? metadataMap, FirmwareArtifactIdentity? artifactIdentity,
        IEnumerable<FirmwareResolvedMetadataStructure> structures, SourceEnvelopeExtent? sourceEnvelope,
        IReadOnlyList<FirmwareArtifactIdentity> capturedArtifacts)
    {
        FirmwareResolvedMetadataStructure[] snapshot = ImmutableReferenceSnapshot.CreateUnique(structures,
            static structure => structure.StructureDefinition.StructureId,
            "Resolved metadata structures must be non-null and unique.",
            "Resolved metadata structures must be non-null and unique.", StringComparer.Ordinal);
        if (snapshot.Any(structure => structure.MapId != mapId || metadataMap is null ||
            metadataMap.MapId != mapId || metadataMap.CapacityBytes != geometry.CapacityBytes ||
            metadataMap.AddressSpaceId != geometry.AddressSpaceId ||
            !metadataMap.Applicability.MemberIds.Contains(memberId, StringComparer.Ordinal) ||
            !metadataMap.Applicability.ModeIds.Contains(modeId, StringComparer.Ordinal) ||
            !metadataMap.Applicability.TopologyRequirement.Matches(topology) ||
            geometry.Regions.Count != metadataMap.Regions.Count ||
            !geometry.Regions.SequenceEqual(metadataMap.Regions) ||
            !HasExactArtifact(structure.ArtifactIdentity) ||
            structure.PhysicalMemberId != memberId || structure.PhysicalModeId != modeId ||
            structure.PhysicalCapacityBytes != geometry.CapacityBytes || structure.PhysicalTopology != topology ||
            !metadataMap.MetadataSetBindings.Any(binding => binding.Value.Structures.Any(candidate =>
                ReferenceEquals(candidate, structure.StructureDefinition))) ||
            structure.LocatorOutcome.ResolvedRange.AddressSpaceId != geometry.AddressSpaceId ||
            structure.LocatorOutcome.ResolvedRange.Range.EndExclusive > structure.ArtifactIdentity.LengthBytes))
        {
            throw new ArgumentException("Captured metadata must retain the exact IC map and immutable artifact extent.", nameof(structures));
        }
        Array.Sort(snapshot, static (left, right) => StringComparer.Ordinal.Compare(
            left.StructureDefinition.StructureId, right.StructureDefinition.StructureId));
        return Array.AsReadOnly(snapshot);

        bool HasExactArtifact(FirmwareArtifactIdentity actual)
        {
            FirmwareArtifactIdentity? expected = artifactIdentity ?? capturedArtifacts.FirstOrDefault(artifact => artifact.ArtifactId == actual.ArtifactId);
            long expectedLength = sourceEnvelope?.ActualSourceLength ?? geometry.CapacityBytes;
            return expected is not null && actual == expected && actual.LengthBytes == expectedLength;
        }
    }

    /// <inheritdoc/>
    public TopologyRequirement? TopologyRequirement { get; }
    /// <inheritdoc/>
    public FirmwareNvtEndFlagResolution NvtEndFlagResolution { get; }

    private static string[] SnapshotProcessorWriteViews(string modeId, FirmwareMapGeometry geometry,
        SourceEnvelopeExtent? sourceEnvelope, bool allowsConditionalProcessor, IEnumerable<string>? processorWriteViewIds)
    {
        bool runtimeReference = modeId is ExperienceIds.CtrlRamReplace;
        if (!runtimeReference && sourceEnvelope is not null && !geometry.Regions.Any(region =>
            region.RegionId == sourceEnvelope.RootRegionId && region.Range == new ByteRange(0, geometry.CapacityBytes)))
        {
            throw new ArgumentException("A static source envelope requires the complete canonical template root.", nameof(sourceEnvelope));
        }
        string[] writeViews = ImmutableStringSnapshot.Create(processorWriteViewIds ?? [],
            nameof(processorWriteViewIds), null,
            "Runtime-reference processor write-view ids must be non-empty.",
            "Runtime-reference processor write-view ids must be ordinally unique.");
        return (!runtimeReference && (allowsConditionalProcessor || writeViews.Length != 0)) ||
            (runtimeReference && sourceEnvelope is not null &&
                (sourceEnvelope.ActualOutputLength <= geometry.CapacityBytes ||
                 GetTilingTemplateRootRegionId(geometry) != sourceEnvelope.RootRegionId))
            ? throw new ArgumentException("Runtime reference facts require an exact tiled physical template and reference workflow.",
                nameof(sourceEnvelope))
            : writeViews;
    }

    // The top-level region at offset zero, only when the top-level regions tile the complete template: a runtime
    // envelope anchors on it because a CtrlRAM template need not declare one full-container root.
    private static string? GetTilingTemplateRootRegionId(FirmwareMapGeometry geometry)
    {
        FirmwareRegion[] topLevel =
        [
            .. geometry.Regions
                .Where(static region => region.ParentRegionId is null)
                .OrderBy(static region => region.Range.Start),
        ];
        long cursor = 0;
        foreach (FirmwareRegion region in topLevel)
        {
            if (region.Range.Start != cursor)
            {
                return null;
            }

            cursor = region.Range.EndExclusive;
        }

        return topLevel.Length != 0 && cursor == geometry.CapacityBytes ? topLevel[0].RegionId : null;
    }

    private static void ValidateDeclarations(FirmwareMapGeometry geometry, TopologyRequirement? topologyRequirement,
        TopologySelection? topologySelection, FirmwareNvtEndFlagResolution? nvtEndFlagResolution, string? displayName)
    {
        if (nvtEndFlagResolution is { Succeeded: false } ||
            (topologyRequirement is not null && !topologyRequirement.Matches(topologySelection)) ||
            (nvtEndFlagResolution?.EndFlag is { } endFlag &&
                (endFlag.Position.AddressSpaceId != geometry.AddressSpaceId ||
                 endFlag.Position.Range.EndExclusive > geometry.CapacityBytes)))
        {
            throw new ArgumentException("Physical declarations must apply to the exact IC geometry and topology.");
        }
        if (displayName is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(displayName);
        }
    }
}
