// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleSelector
{
    private static bool DeclaresBankSelection(IcRuleCatalog catalog, IcPublishedRoute route,
        IcCatalogSelectionDeclaration declaration, IcFactValue value)
    {
        return route.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
            route.DynamicPublication is { CompositeProfileId: { Length: > 0 } } &&
            catalog.Ics.TryGetValue(declaration.SourcePath, out IcFacts? ic) &&
            ic.Bindings.TryGetValue(declaration.BindingId, out IcRuleBinding? binding) &&
            catalog.Rules[binding.RuleId].Plans[declaration.PlanId].Settings.Any(setting =>
                setting.Id == "banks" && setting.Type == "choice" && value.Kind == YamlScalarKind.String &&
                setting.Values.Contains(value.Text, StringComparer.Ordinal));
    }
}
