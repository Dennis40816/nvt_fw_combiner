// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Application.Tests.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Application.Tests.Metadata;

/// <summary>Builds metadata entries over a synthetic map the way the IC producer does.</summary>
internal static class IcMetadataTestEntries
{
    internal static IcPhysicalMapCompilationContext Context(FirmwareImageMap map, string memberId,
        string modeId = ExperienceIds.StandardMerge)
    {
        return new(IcCompilationContractTestFixture.Identity(memberId: memberId), modeId,
            map.MapId, map.Geometry, [], topologyRequirement: map.Applicability.TopologyRequirement, metadataMap: map);
    }

    internal static MetadataPlanSourceIdentity Source(IcPhysicalMapCompilationContext context)
    {
        return MetadataPlanSourceIdentity.ForIcSource("synthetic-profile", "1.0.0", context.IcIdentity!);
    }

    internal static IEnumerable<FirmwareMetadataReferenceTarget> Fields(IEnumerable<string> fieldIds)
    {
        return fieldIds.Select(static fieldId =>
            new FirmwareMetadataReferenceTarget(FirmwareMetadataReferenceTargetKind.Field, fieldId));
    }

    internal static MetadataPlanEntry Entry(string bindingId, string spaceId, string slotId,
        IcPhysicalMapCompilationContext context, FirmwareMetadataStructure structure,
        IEnumerable<FirmwareMetadataReferenceTarget> targets, IEnumerable<MetadataReferencePurpose> purposes,
        IEnumerable<string>? evidenceRefs = null)
    {
        FirmwareImageMap map = context.MetadataMap!;
        return MetadataPlanEntry.ForIcContext(bindingId, spaceId, slotId, context, map, map.MetadataSetBindings[0],
            structure, targets, purposes, evidenceRefs ?? [], Source(context));
    }
}
