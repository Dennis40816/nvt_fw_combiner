// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcRuleSelector
{
    private static IcCatalogIssue? PublishedSelectionIdentityIssue(IcRuleCatalog catalog, IcPublishedRoute route,
        IcCatalogSelectionDeclaration declaration, IcRuleSelection selection,
        ImmutableDictionary<string, IcFactValue> requestFacts)
    {
        IcCatalogIssue? issue = IcCatalogProjector.SelectionIdentityIssue(catalog, route.Publication.Axes, declaration, selection);
        if (issue?.Code != IcCatalogIssueCode.SelectionIdentityMismatch ||
            route.Publication.Axes.WorkflowId != ExperienceIds.CtrlRamReplace ||
            route.DynamicPublication is not { CompositeProfileId: null } ||
            !selection.Layout.Banks.IsEmpty || requestFacts.Count != 1 || !requestFacts.ContainsKey("ic-count"))
        {
            return issue;
        }

        // Select evaluated the original binding's complete conditions and resolved its declared plan link.
        // Only count-selected layout/plan identities may vary; source, IC and workflow authority still apply.
        return IcCatalogProjector.SelectionIdentityIssue(catalog, route.Publication.Axes,
            declaration with { LayoutId = selection.Layout.Id, PlanId = selection.Plan.Id }, selection);
    }
}
