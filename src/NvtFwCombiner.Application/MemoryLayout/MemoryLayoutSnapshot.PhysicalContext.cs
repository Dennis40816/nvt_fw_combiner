// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.MemoryLayout;

public sealed partial class MemoryLayoutSnapshot
{
    internal MemoryLayoutSnapshot(ResolvedCapability capability, ActiveSessionSnapshot authoring,
        IPhysicalCompilationContext context, long capacity,
        IReadOnlyList<MemoryLayoutSegment> beforeSegments, IReadOnlyList<MemoryLayoutSegment> afterSegments,
        IEnumerable<MemoryLayoutPendingItem> pendingItems, IReadOnlyList<MemoryLayoutSectionLocator> sectionLocators,
        IReadOnlyList<MemoryLayoutBankLocator> banks, MemoryLayoutProjectedFacts? facts = null)
        : this(capability, authoring, MemoryLayoutGeometryKind.PhysicalMap,
            context.Geometry, context.MapId, context.Geometry.AddressSpaceId, capacity,
            beforeSegments, afterSegments, pendingItems, sectionLocators, banks, facts)
    {
    }
}
