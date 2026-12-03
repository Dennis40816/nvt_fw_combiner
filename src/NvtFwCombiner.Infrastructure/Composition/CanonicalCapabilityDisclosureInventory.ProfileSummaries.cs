// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal static partial class CanonicalCapabilityDisclosureInventory
{
    internal static CapabilityProfileSummary CreateProfileSummary(
        CompiledComposition composition, string profileId, string icId, CompositionKind compositionKind)
    {
        return CapabilityProfileSummary.FromCompiled(composition) with
        {
            ProfileId = profileId,
            IcId = icId,
            CompositionKind = compositionKind,
        };
    }

    internal static CapabilityProfileSummary CreateProfileSummary(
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
