// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Pairs the fourteen reference-base layouts with their existing published bank selections.</summary>
public sealed partial class IcMetadataComparisonFixture
{
    internal static (string File, string Layout, string Family, string Map, int Pins)[] ReferenceBaseLayouts()
    {
        return [.. IcMetadataComparisonInventory.Rows().Where(static row => row.Pins is 13 or 14 or 16)];
    }

    internal static (IcPublishedRoute Route, IcCatalogSelectionDeclaration Declaration, IcRuleSelection Selection)[] ReferenceBaseSelections(
        IcRuleCatalog catalog, string file, string layout)
    {
        IcRuleBinding binding = Assert.Single(catalog.Ics[file].Bindings.Values,
            candidate => candidate.Plans.Any(plan => plan.LayoutId == layout));
        IcPublishedRoute route = Assert.Single(catalog.PublishedRoutes, candidate => candidate.Publication.Selections
            .Any(declaration => declaration.SourcePath == file && declaration.BindingId == binding.Id));
        IcCatalogSelectionDeclaration[] declarations = [.. route.Publication.Selections.Where(
            candidate => candidate.SourcePath == file && candidate.BindingId == binding.Id)];
        Assert.NotEmpty(declarations);
        string[] banks = ["a", "b", "both"];
        return [.. banks.Select(bank => Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(catalog,
                route.Publication.Axes.IcId, binding.Id, declarations[0].Facts.SetItem("setting.banks", IcFactValue.String(bank)))).Value)
            .Where(selection => selection.Layout.Id == layout)
            .Select(selection => (route, PublishedDeclaration(declarations, selection), selection))];
    }

    /// <summary>
    /// A route that publishes one row per bank must match each bank by layout, plan and facts. A single
    /// row serves every bank choice, so it must still name the selected layout and plan.
    /// </summary>
    internal static IcCatalogSelectionDeclaration PublishedDeclaration(
        IcCatalogSelectionDeclaration[] declarations, IcRuleSelection selection)
    {
        if (declarations is [IcCatalogSelectionDeclaration only])
        {
            Assert.Equal((selection.Binding.Id, selection.Layout.Id, selection.Plan.Id),
                (only.BindingId, only.LayoutId, only.PlanId));
            return only;
        }

        return Assert.Single(declarations, candidate => IcRuleRouteComparisonFixture.MatchesSelection(
            candidate, selection.Binding.Id, selection.Layout.Id, selection.Plan.Id, selection.Facts));
    }

    internal static (BankReplaceRouteBinding Route, TrustedMapBoundProfileDeclaration Local) ReferenceBaseLocal(string routeId)
    {
        BankReplaceRouteBinding route = Assert.IsType<BankReplaceRouteBinding>(
            CanonicalDynamicRouteInventory.FindBankReplaceBinding(routeId));
        BankReferenceDefinitionSource local = route.Definition.Local;
        TrustedMapBoundProfileDeclaration declaration = BuiltInV2BundleRegistry.All[route.Local.Route.BundleId]
            .GetMapBoundDeclaration(local.ProfileId, local.ProfileVersion, local.MemberId,
                ExperienceIds.CtrlRamReplace, local.MapId);
        return (route, declaration);
    }
}
