// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleSelector
{
    // Selection still evaluates the complete binding and checks the published layout/plan identity.
    private static bool DeclaresCtrlRamCount(IcRuleCatalog catalog, IcPublishedRoute route,
        IcCatalogSelectionDeclaration declaration)
    {
        return route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
            route.DynamicPublication is { CompositeProfileId: null } &&
            catalog.Ics.TryGetValue(declaration.SourcePath, out IcFacts? ic) &&
            ic.Bindings.TryGetValue(declaration.BindingId, out IcRuleBinding? binding) &&
            binding.Variants.SelectMany(static variant => variant.Cases)
                .Where(item => item.LayoutId == declaration.LayoutId)
                .SelectMany(static item => item.When.Conditions)
                .Any(static condition => condition.FactId == "ic-count" &&
                    condition is WhenCondition<IcFactValue>.EqualTo or WhenCondition<IcFactValue>.AtLeast);
    }
}
