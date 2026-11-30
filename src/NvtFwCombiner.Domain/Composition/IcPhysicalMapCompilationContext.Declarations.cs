// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Domain.Composition;

public sealed partial class IcPhysicalMapCompilationContext
{
    /// <inheritdoc/>
    public string? DisplayName { get; }
    /// <inheritdoc/>
    public long CapacityBytes => Geometry.CapacityBytes;
    /// <inheritdoc/>
    public IReadOnlyList<FirmwareResolvedMetadataStructure> ResolvedMetadataStructures { get; }

    private static System.Collections.ObjectModel.ReadOnlyCollection<FirmwareResolvedMetadataStructure> SnapshotResolvedMetadata(string mapId,
        FirmwareMapGeometry geometry, IEnumerable<FirmwareResolvedMetadataStructure> structures)
    {
        FirmwareResolvedMetadataStructure[] snapshot = ImmutableReferenceSnapshot.CreateUnique(structures,
            static structure => structure.StructureDefinition.StructureId,
            "Resolved metadata structures must be non-null and unique.",
            "Resolved metadata structures must be non-null and unique.", StringComparer.Ordinal);
        if (snapshot.Any(structure => structure.MapId != mapId ||
            structure.LocatorOutcome.ResolvedRange.AddressSpaceId != geometry.AddressSpaceId ||
            structure.LocatorOutcome.ResolvedRange.Range.EndExclusive > structure.ArtifactIdentity.LengthBytes))
        {
            throw new ArgumentException("Captured metadata must retain the exact IC map and immutable artifact extent.", nameof(structures));
        }
        Array.Sort(snapshot, static (left, right) => StringComparer.Ordinal.Compare(
            left.StructureDefinition.StructureId, right.StructureDefinition.StructureId));
        return Array.AsReadOnly(snapshot);
    }

    /// <inheritdoc/>
    public TopologyRequirement? TopologyRequirement { get; }
    /// <inheritdoc/>
    public FirmwareNvtEndFlagResolution NvtEndFlagResolution { get; }

    private static string[] SnapshotProcessorWriteViews(string modeId, FirmwareMapGeometry geometry,
        SourceEnvelopeExtent? sourceEnvelope, bool allowsConditionalProcessor, IEnumerable<string>? processorWriteViewIds)
    {
        bool runtimeReference = modeId is ExperienceIds.GeneralReplace or ExperienceIds.CtrlRamReplace;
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
                 RuntimeReferenceReplaceV2CompilationContext.GetTilingTemplateRootRegionId(geometry) != sourceEnvelope.RootRegionId))
            ? throw new ArgumentException("Runtime reference facts require an exact tiled physical template and reference workflow.",
                nameof(sourceEnvelope))
            : writeViews;
    }

    private static void ValidateDeclarations(FirmwareMapGeometry geometry, TopologyRequirement? topologyRequirement,
        TopologySelection? topologySelection, FirmwareNvtEndFlagResolution? nvtEndFlagResolution, string? displayName)
    {
        if (nvtEndFlagResolution?.UsesLegacyCompatibilityRead == true ||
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
