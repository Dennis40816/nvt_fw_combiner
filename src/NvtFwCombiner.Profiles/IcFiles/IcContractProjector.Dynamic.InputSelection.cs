// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    internal static bool IsAuxiliaryGroupMember(IcViewContract contract, string memberSlotId)
    {
        return contract.Inputs.Any(input => input.SlotId == memberSlotId &&
            input.ArtifactClass == CompiledInputArtifactClass.Auxiliary);
    }

    // Selections can share a plan. An input is not listed only when both the selected layout requires it
    // to be absent and the selection contract has no slot for it.
    internal static bool IsNotAnInput(IcRuleSelection selection, string inputId)
    {
        return selection.Contract is { } contract && !contract.Inputs.Any(slot => slot.SlotId == inputId) &&
            selection.Binding.Variants.SelectMany(static variant => variant.Cases)
                .Where(item => item.LayoutId == selection.Layout.Id)
                .All(item => item.When.Conditions.Any(condition =>
                    condition is WhenCondition<IcFactValue>.Absent absent && absent.FactId == inputId));
    }

    internal static HashSet<string> ProjectActiveInputSlotIds(IcRuleSelection selection, IcViewContract contract)
    {
        HashSet<string> grouped = [.. contract.Groups.SelectMany(static group => group.Definition.MemberSlotIds)];
        return [.. contract.Inputs.Where(input => input.Required ||
            (!grouped.Contains(input.SlotId) && selection.Plan.UsesInputs.Contains(input.SlotId, StringComparer.Ordinal)) ||
            selection.Facts.ContainsKey(input.SlotId)).Select(static input => input.SlotId)];
    }

    internal static bool MatchesMapInputSelection(IcRuleSelection selection, IReadOnlyCollection<string>? requestedSlots,
        out string? code)
    {
        code = null;
        IcViewContract contract = selection.Contract!;
        // The AB function-open default selects firmware group members, as in V2, without auxiliary inputs.
        // Other workflows retain the compiler's minimum-selection default.
        HashSet<string>? requested = requestedSlots?.ToHashSet(StringComparer.Ordinal) ??
            (selection.Plan.Traits.IsAb
                ? [.. contract.Groups.SelectMany(static group => group.Definition.MemberSlotIds)
                    .Where(id => !IsAuxiliaryGroupMember(contract, id))] : null);
        if (requested is not null && CompositionOperationAdmission.UnknownInputSelectionIssues(
            contract.Inputs.Select(static input => input.SlotId).ToHashSet(StringComparer.Ordinal), requested).Length > 0)
        {
            code = ProfileCompilationIssueCodes.InputSelectionInvalid;
            return false;
        }
        foreach (IcInputGroup group in contract.Groups)
        {
            if (requested is not null && group.Definition.MemberSlotIds.Where(requested.Contains)
                .Except(group.Applicable, StringComparer.Ordinal).Any())
            {
                code = "profile.v2.plan.input-selection-not-applicable";
                return false;
            }
            string[] selected = CompositionOperationAdmission.SelectApplicableInputSlots(group.Applicable,
                group.Definition.MinimumSelected, requested);
            if (selected.Length < group.Definition.MinimumSelected || selected.Length > Math.Min(group.Definition.MaximumSelected, group.Applicable.Length))
            {
                code = ProfileCompilationIssueCodes.InputSelectionInvalid;
                return false;
            }
            string[] declared = [.. group.Applicable.Where(selection.Facts.ContainsKey)];
            if (!declared.ToHashSet(StringComparer.Ordinal).SetEquals(selected))
            {
                return false;
            }
        }
        return true;
    }
}
