// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static class CapabilityProfileSummaryProjection
{
    internal static CapabilityProfileSummary FromCompiled(
        CompiledComposition composition, string profileId, string icId, CompositionKind compositionKind)
    {
        return CapabilityProfileSummary.FromCompiled(composition) with
        {
            ProfileId = profileId,
            IcId = icId,
            CompositionKind = compositionKind,
        };
    }

    internal static CapabilityProfileSummary FromDeclaration(
        string profileId, string icId, CompositionKind compositionKind,
        IEnumerable<CompositionInputSlotDefinition> inputs,
        IEnumerable<(string SpaceId, string SlotId)> spaces,
        string outputFileName, IcNumberInputMode? numberInputMode)
    {
        HashSet<string> requiredSlots = inputs.Where(static input => input.Required)
            .Select(static input => input.SlotId).ToHashSet(StringComparer.Ordinal);
        string[] requiredSpaces = [.. spaces.Where(space => requiredSlots.Contains(space.SlotId))
            .Select(static space => space.SpaceId).Order(StringComparer.Ordinal)];
        return new CapabilityProfileSummary(profileId, icId, compositionKind, Array.AsReadOnly(requiredSpaces),
            outputFileName, numberInputMode, CompileSucceeded: false, [], DeclarationReady: true);
    }
}
