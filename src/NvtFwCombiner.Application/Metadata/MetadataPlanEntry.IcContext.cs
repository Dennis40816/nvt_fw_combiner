// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Metadata;

public sealed partial class MetadataPlanEntry
{
    /// <summary>Creates a source-bound IC entry using the exact declared map and metadata-set binding.</summary>
    public static MetadataPlanEntry ForIcContext(string bindingId, string spaceId, string slotId,
        IcPhysicalMapCompilationContext context, FirmwareImageMap imageMap,
        FirmwareMapFactBinding<FirmwareMetadataSet> metadataSetBinding,
        FirmwareMetadataStructure structureDefinition,
        IEnumerable<FirmwareMetadataReferenceTarget> targetReferences,
        IEnumerable<MetadataReferencePurpose> purposes, IEnumerable<string> evidenceRefs,
        MetadataPlanSourceIdentity sourceIdentity)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(sourceIdentity);
        return sourceIdentity.IcIdentity != context.IcIdentity
            ? throw new ArgumentException("IC metadata must retain the producer's exact source snapshot.", nameof(sourceIdentity))
            : new MetadataPlanEntry(bindingId, spaceId, slotId, null, RequireIcMap(context, imageMap),
                context.MemberId, null, null, null, metadataSetBinding, structureDefinition,
                targetReferences, purposes, evidenceRefs, context);
    }

    /// <summary>Exact physical IC context; absent for family-backed entries.</summary>
    public IcPhysicalMapCompilationContext? IcContext { get; }

    internal string ModeId => IcContext?.ModeId ?? ResolvedMap.ModeId;
    internal TopologySelection? TopologySelection => IcContext?.TopologySelection ?? ProfileMap?.TopologySelection;

    internal bool HasSameSource(MetadataPlanEntry other)
    {
        return ReferenceEquals(FamilySource, other.FamilySource) &&
            ReferenceEquals(ProfileMap, other.ProfileMap) && ReferenceEquals(IcContext, other.IcContext);
    }

    internal bool MatchesCompilationContext(IPhysicalCompilationContext context)
    {
        return context is MapBoundV2CompilationContext legacy
            ? ReferenceEquals(ProfileMap, legacy.ResolvedMap)
            : ReferenceEquals(IcContext, context);
    }

    internal bool MatchesClassificationContext(IPhysicalCompilationContext context)
    {
        return context is MapBoundV2CompilationContext legacy
            ? ImageMap.MapId == legacy.MapId && MemberId == legacy.MemberId &&
                legacy.MatchesFamilyContentHash(FamilyDefinition.FamilyContentHash) &&
                ResolvedMap.ResolutionFingerprint == legacy.ResolvedMap.ResolutionFingerprint
            : ReferenceEquals(IcContext, context);
    }

    /// <summary>
    /// Creates the inputs that read this entry from one capture of its own space. An IC entry carries
    /// the exact topology of its compiled map, which the physical resolver verifies. A family-backed
    /// entry requests none.
    /// </summary>
    internal FirmwareMapResolutionInputs CreateSourceInputs(ReadOnlyMemory<byte> image)
    {
        return new FirmwareMapResolutionInputs(MemberId, ModeId, ImageMap.CapacityBytes,
            IcContext?.TopologySelection, [new FirmwareArtifactPayload(SpaceId, image.Span)]);
    }

    internal FirmwareMetadataStructureResolution ResolveStructure(FirmwareMapResolutionInputs inputs)
    {
        return IcContext is null
            ? FamilyDefinition.ResolveMetadataStructure(ImageMap.MapId, StructureDefinition.StructureId, inputs)
            : FirmwareFamilyResolutionDefinition.ResolvePhysicalMetadataStructure(ImageMap, StructureDefinition, inputs);
    }

    private static FirmwareImageMap RequireIcMap(IcPhysicalMapCompilationContext context, FirmwareImageMap imageMap)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(imageMap);
        FirmwareMapGeometry geometry = context.Geometry;
        if (!ReferenceEquals(context.MetadataMap, imageMap) ||
            !imageMap.Applicability.MemberIds.Contains(context.MemberId, StringComparer.Ordinal) ||
            !imageMap.Applicability.ModeIds.Contains(context.ModeId, StringComparer.Ordinal) ||
            context.TopologyRequirement != imageMap.Applicability.TopologyRequirement ||
            !imageMap.Applicability.TopologyRequirement.Matches(context.TopologySelection) ||
            context.MapId != imageMap.MapId || geometry.CapacityBytes != imageMap.CapacityBytes ||
            geometry.AddressSpaceId != imageMap.AddressSpaceId || geometry.Regions.Count != imageMap.Regions.Count ||
            !geometry.Regions.SequenceEqual(imageMap.Regions))
        {
            throw new ArgumentException("IC metadata must retain the exact compiled physical map.", nameof(imageMap));
        }
        FirmwareFamilyResolutionDefinition.ValidatePhysicalMetadataMap(imageMap);
        return imageMap;
    }
}
