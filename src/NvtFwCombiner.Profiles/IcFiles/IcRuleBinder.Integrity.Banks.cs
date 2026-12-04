// Copyright (c) 2026 Dennis Liu. All rights reserved.

using System.Collections.Immutable;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleBinder
{
    // Project the existing local preservation and finalizer facts. Compilation
    // still owns bank selection, rebasing, processor execution and write ranges.
    private static ImmutableArray<string> BankIntegrityStages(IcLayout layout, IcFacts? ic, IcRulePlan? plan)
    {
        if (ic is null || plan is null)
        {
            throw ErrorAt(layout, "bank-processing");
        }

        HashSet<string> stages = new(StringComparer.Ordinal);
        foreach (IcBankProcessing bank in layout.BankProcessing)
        {
            if (!ic.Bindings.TryGetValue(bank.RuleId, out IcRuleBinding? binding))
            {
                throw DanglingAt(layout, bank.RuleId);
            }

            if (binding.Plans.IsEmpty)
            {
                throw ErrorAt(layout, bank.RuleId);
            }

            foreach (IcPlanBinding local in binding.Plans)
            {
                if (!ic.Layouts.TryGetValue(local.LayoutId, out IcLayout? raw) || !raw.BankProcessing.IsEmpty)
                {
                    throw ErrorAt(layout, local.LayoutId);
                }

                IcLayout effective = IntegrityLayout(raw, local);
                if (IcMetadataProjector.UnknownIntegrityErrors(effective).FirstOrDefault() is { } unknown)
                {
                    throw new IcBindingException(unknown);
                }

                ImmutableArray<string> localStages = [.. effective.Integrity.SelectMany(static item => item.ProcessorStages)];
                if (localStages.IsEmpty)
                {
                    throw ErrorAt(layout, "bank-processing.stages");
                }

                stages.UnionWith(localStages);
            }

            if (bank.Finalize is { } finalize && !plan.Post.IsEmpty)
            {
                IcIntegrity stage = layout.Integrity.FirstOrDefault(item => item.Run == finalize)
                    ?? throw DanglingAt(layout, finalize);
                _ = stages.Add(stage.Id);
            }
        }

        return [.. stages.Order(StringComparer.Ordinal)];
    }

    // This projection runs before the reference pass, so it reports an unknown authored name the same way.
    private static IcBindingException DanglingAt(IcLayout layout, string id)
    {
        return new IcBindingException(new IcFileError(IcFileErrorCode.DanglingReference, layout.Mark, id));
    }
}
