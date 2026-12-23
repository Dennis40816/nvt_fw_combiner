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
            .Select(static entry => entry.WithSlot(CompositionAddressSpaceIds.ReferenceBase))];
        return entries.Length != 0 && entries.All(entry => entry.ImageMap.MapId == mapId)
            ? new MetadataPlanDefinition(entries, sourcePlan.SourceIdentity)
            : throw new InvalidDataException($"Exact Standard Merge map '{mapId}' has no matching report-classification plan.");
    }
}
