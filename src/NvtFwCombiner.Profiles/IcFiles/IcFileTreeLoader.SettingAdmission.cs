// Copyright (c) 2026. All rights reserved.

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcFileTreeLoader
{
    private static void ValidateBindingDefaults(IcRuleBinding binding, IcRule rule, YamlNode node)
    {
        Dictionary<string, IcFactValue> defaults = new(StringComparer.Ordinal);
        foreach (IcPlanBinding link in binding.Plans)
        {
            IcRulePlan plan = Find(rule.Plans, link.PlanId, node);
            foreach (IcSetting setting in plan.Settings.Concat(plan.OptionDefaults))
            {
                if (setting.Default is not { } value)
                {
                    continue;
                }
                if (defaults.TryGetValue(setting.Id, out IcFactValue? previous) && previous != value)
                {
                    throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField,
                        plan.Mark, "setting." + setting.Id + ".default", binding.Id));
                }
                defaults[setting.Id] = value;
            }
        }
    }
}
