// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleSelector
{
    // Candidate discovery projects declarations only; SelectPublished still evaluates every binding condition.
    internal static int[] BankReferenceCountCandidates(IcRuleSelection selection)
    {
        return [.. selection.Layout.BankProcessing.Where(static bank => bank.Bank == "a-bank")
            .SelectMany(bank => selection.Ic.Bindings[bank.RuleId].Variants)
            .SelectMany(static variant => variant.Cases).SelectMany(static item => item.When.Conditions)
            .OfType<WhenCondition<IcFactValue>.EqualTo>().Where(static condition => condition.FactId == "ic-count")
            .Select(static condition => checked((int)ParseInteger(condition.Expected))).Distinct()];
    }
}
