// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleSelector
{
    // A missing optional input can omit a writer only when every other
    // condition holds. Static trace and first-write lowering share this proof.
    internal static IcInput? OmittedOptionalInput(IcStep step, IcRuleSelection selection)
    {
        WhenCondition<IcFactValue>.Present[] present = [.. step.When.Conditions.OfType<WhenCondition<IcFactValue>.Present>()];
        return present is [WhenCondition<IcFactValue>.Present condition] &&
            !selection.Facts.ContainsKey(condition.FactId) &&
            OptionalPlanInput(selection, condition.FactId) is { } input &&
            Matches(new IcWhen([.. step.When.Conditions.Where(item => item != condition)]), selection.Facts, step.Mark)
            ? input : null;
    }

    internal static bool InactiveOptionalInputs(IcStep step, IcRuleSelection selection)
    {
        WhenCondition<IcFactValue>[] inactive = [.. step.When.Conditions.Where(condition =>
            !Matches(new IcWhen([condition]), selection.Facts, step.Mark))];
        return inactive.Length > 0 && inactive.All(condition =>
            condition is WhenCondition<IcFactValue>.Present or WhenCondition<IcFactValue>.Absent &&
            OptionalPlanInput(selection, condition.FactId) is not null);
    }

    private static IcInput? OptionalPlanInput(IcRuleSelection selection, string factId)
    {
        return selection.Plan.UsesInputs.Contains(factId, StringComparer.Ordinal) &&
            selection.Layout.Inputs.TryGetValue(factId, out IcInput? input) &&
            !input.Required && input.MinimumCount == 0 ? input : null;
    }
}
