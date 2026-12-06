// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleSelector
{
    internal static ImmutableDictionary<string, IcFactValue> RequestDefaults(
        IcRuleCatalog catalog, IcCatalogSelectionDeclaration declaration)
    {
        IcRuleBinding binding = catalog.Ics[declaration.SourcePath].Bindings[declaration.BindingId];
        return catalog.Rules[binding.RuleId].Plans[declaration.PlanId].Settings
            .Where(static setting => setting.Type == "fill-byte")
            .ToImmutableDictionary(static setting => "setting." + setting.Id, static setting => setting.Default!, StringComparer.Ordinal);
    }

    internal static IcRulePlan ResolveInitializer(IcRulePlan plan, ImmutableDictionary<string, IcFactValue>.Builder active)
    {
        return !plan.Settings.Any(static setting => setting.Type == "fill-byte") ? plan
            : plan is { Kind: ExperienceIds.GeneralMerge, Initial.Kind: IcInitialKind.Blank }
            ? plan with { Initial = plan.Initial with { Fill = checked((byte)ParseInteger(active["setting.requested-fill-byte"])) } }
            : throw new IcBindingException(new IcFileError(IcFileErrorCode.InvalidField, plan.Mark, "setting.requested-fill-byte"));
    }
}
