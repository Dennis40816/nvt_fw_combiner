// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<List<IcRuleSelection>> ReadMapBoundSelections(
        CapabilityRouteIdentity identity, IcPublishedRoute row)
    {
        List<IcRuleSelection> selections = [];
        foreach (IcCatalogSelectionDeclaration declaration in row.Publication.Selections)
        {
            BuiltInFirmwareSourceResult<IcRuleSelection> selected = _compilation.SelectDynamicDeclaration(identity, declaration, declaration.Facts);
            if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
            {
                return new BuiltInFirmwareSourceResult<List<IcRuleSelection>>.Refused(refused.Refusal);
            }
            selections.Add(selected.Require());
        }
        return new BuiltInFirmwareSourceResult<List<IcRuleSelection>>.Available(selections);
    }

    private static IcRuleSelection? FindCoveringMapBoundSelection(IReadOnlyList<IcRuleSelection> selections)
    {
        return selections.Where(candidate => candidate.Contract is { } contract && selections.All(selection =>
                selection.Contract is { } other &&
                other.Inputs.All(input => contract.Inputs.Any(member => member.SlotId == input.SlotId &&
                    member.Role == input.Role && member.ArtifactClass == input.ArtifactClass)) &&
                other.Bindings.All(binding => contract.Bindings.Any(member => member.SourceInput == binding.SourceInput &&
                    member.Definition.SlotId == binding.Definition.SlotId &&
                    member.Definition.AddressSpaceId == binding.Definition.AddressSpaceId &&
                    member.Definition.InstancePolicy == binding.Definition.InstancePolicy)) &&
                other.Groups.All(group => contract.Groups.Any(member => member.Definition.GroupId == group.Definition.GroupId))))
            .OrderBy(static selection => selection.Contract!.Id, StringComparer.Ordinal).FirstOrDefault();
    }

    // The caller compares every ordered pair, so neither missing groups nor shared definitions depend on route order.
    private static bool SameMapBoundGroups(IcRuleSelection first, IcRuleSelection next)
    {
        return first.Contract!.Groups.All(group =>
            next.Contract!.Groups.FirstOrDefault(item => item.Definition.GroupId == group.Definition.GroupId) is { } candidate
                ? candidate.Definition.MinimumSelected == group.Definition.MinimumSelected &&
                    candidate.Definition.MaximumSelected == group.Definition.MaximumSelected &&
                    candidate.Definition.MemberSlotIds.SequenceEqual(group.Definition.MemberSlotIds, StringComparer.Ordinal)
                : group.Definition.MinimumSelected == 0 &&
                    group.Definition.MemberSlotIds.All(id => IcContractProjector.IsNotAnInput(next, id)));
    }
}
