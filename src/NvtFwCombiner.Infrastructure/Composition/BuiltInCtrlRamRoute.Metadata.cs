// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial record BuiltInCtrlRamRoute
{
    internal static MetadataPlanDefinition ProjectReportMetadata(MetadataPlanDefinition sourcePlan, string mapId)
    {
        MetadataPlanEntry[] entries = [.. sourcePlan.Entries
            .Where(static entry => entry.Purposes.Contains(MetadataReferencePurpose.ReportClassification))
            .Select(entry => entry.IcContext is { } context
                ? MetadataPlanEntry.ForIcContext(entry.BindingId, entry.SpaceId, CompositionAddressSpaceIds.ReferenceBase,
                    context, entry.ImageMap, entry.MetadataSetBinding, entry.StructureDefinition,
                    entry.TargetReferences, entry.Purposes, entry.EvidenceRefs,
                    sourcePlan.SourceIdentity ?? throw new InvalidOperationException("An IC metadata source is required."))
                : new MetadataPlanEntry(entry.BindingId, entry.SpaceId, CompositionAddressSpaceIds.ReferenceBase,
                    entry.FamilyDefinition, entry.ResolvedMap, entry.MetadataSetBinding, entry.StructureDefinition,
                    entry.TargetReferences, entry.Purposes, entry.EvidenceRefs))];
        return entries.Length != 0 && entries.All(entry => entry.ImageMap.MapId == mapId)
            ? new MetadataPlanDefinition(entries, sourcePlan.SourceIdentity)
            : throw new InvalidDataException($"Exact Standard Merge map '{mapId}' has no matching report-classification plan.");
    }
}
