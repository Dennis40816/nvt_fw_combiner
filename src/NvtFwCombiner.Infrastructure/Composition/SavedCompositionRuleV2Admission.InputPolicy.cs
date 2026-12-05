// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial record SavedRuleV2ParentInputPolicy
{
    internal static SavedRuleV2ParentInputPolicy FromSlot(CompositionInputSlotDefinition slot)
    {
        return new SavedRuleV2ParentInputPolicy(slot.SlotId, slot.Role, slot.Cardinality, [.. slot.AcceptedExtensions]);
    }
}
