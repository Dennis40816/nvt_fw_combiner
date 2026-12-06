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
            selection.Plan.UsesInputs.Contains(condition.FactId, StringComparer.Ordinal) &&
            selection.Layout.Inputs.TryGetValue(condition.FactId, out IcInput? input) &&
            !input.Required && input.MinimumCount == 0 &&
            Matches(new IcWhen([.. step.When.Conditions.Where(item => item != condition)]), selection.Facts, step.Mark)
            ? input : null;
    }
}
