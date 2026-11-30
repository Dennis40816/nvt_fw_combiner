// Copyright (c) 2026 Dennis Liu. All rights reserved.

namespace NvtFwCombiner.Profiles.IcFiles;

// Symbolic admission for the same condition algebra evaluated by WhenEvaluator.
// No sampled firmware/version values stand in for an overlap proof.
internal static class IcConditionAdmission
{
    internal static void Validate(IcWhen when, SourceMark mark)
    {
        if (!Satisfiable(when.Conditions))
        {
            throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidCondition, mark));
        }
    }

    internal static void ValidateVariants(IcRuleBinding binding)
    {
        foreach (IcVariant variant in binding.Variants)
        {
            for (int index = 0; index < variant.Cases.Length; index++)
            {
                for (int previous = 0; previous < index; previous++)
                {
                    if (Satisfiable(variant.Cases[previous].When.Conditions.Concat(variant.Cases[index].When.Conditions)))
                    {
                        throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidCondition, binding.Mark, binding.Id, "overlapping variants"));
                    }
                }
            }
        }
    }

    private static bool Satisfiable(IEnumerable<WhenCondition<IcFactValue>> conditions)
    {
        foreach (IGrouping<string, WhenCondition<IcFactValue>> group in conditions.GroupBy(static condition => condition.FactId, StringComparer.Ordinal))
        {
            WhenCondition<IcFactValue>[] terms = [.. group];
            if (terms.Any(static term => term is WhenCondition<IcFactValue>.Absent))
            {
                if (terms.Any(static term => term is not WhenCondition<IcFactValue>.Absent))
                {
                    return false;
                }

                continue;
            }

            IcFactValue[] equals = [.. terms.OfType<WhenCondition<IcFactValue>.EqualTo>().Select(static term => term.Expected).Distinct()];
            if (equals.Length > 1)
            {
                return false;
            }

            if (equals is [IcFactValue expected])
            {
                Dictionary<string, IcFactValue> facts = new(StringComparer.Ordinal) { [group.Key] = expected };
                if (terms.Any(term => !IcDocument.Value(WhenEvaluator.Evaluate(term, facts, IcFactComparer.Instance))))
                {
                    return false;
                }

                continue;
            }

            IcFactValue? minimum = null;
            IcFactValue? maximum = null;
            bool exclusive = false;
            foreach (WhenCondition<IcFactValue> term in terms)
            {
                if (term is WhenCondition<IcFactValue>.AtLeast lower &&
                    (minimum is null || IcFactComparer.Instance.Compare(lower.Minimum, minimum) > 0))
                {
                    minimum = lower.Minimum;
                }

                IcFactValue? upper = term switch
                {
                    WhenCondition<IcFactValue>.AtMost bound => bound.Maximum,
                    WhenCondition<IcFactValue>.Below bound => bound.Maximum,
                    _ => null,
                };
                if (upper is not null)
                {
                    int comparison = maximum is null ? -1 : IcFactComparer.Instance.Compare(upper, maximum);
                    if (comparison <= 0)
                    {
                        exclusive = term is WhenCondition<IcFactValue>.Below || (comparison == 0 && exclusive);
                        maximum = upper;
                    }
                }
            }

            if (minimum is not null && maximum is not null)
            {
                int comparison = IcFactComparer.Instance.Compare(minimum, maximum);
                if (comparison > 0 || (comparison == 0 && exclusive))
                {
                    return false;
                }
            }
        }

        return true;
    }
}
