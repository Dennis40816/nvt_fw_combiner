// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.TestSupport;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves the published template gate while overlay adoption remains an in-memory candidate.</summary>
public sealed partial class IcPublishedPlanBindingTests
{
    /// <summary>An existing Copy-plan pin cannot admit a candidate overlay with a different executable contract.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-standard-merge-256k", 0x40000)]
    [InlineData("NT51951", "nt51951-standard-merge-512k", 0x80000)]
    public void CopyPlanPinCannotAdmitOverlayCandidate(string icId, string mapId, long capacity)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(mapId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcPublishedRoute route = Assert.Single(catalog.PublishedRoutes, row =>
            row.Publication.Axes.IcId == icId && row.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge &&
            row.Publication.Axes.MapVariant == mapId);
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0];
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, icId, declaration.BindingId, declaration.Facts)).Value;
        IcRuleCompileRequest request = new(
            [new IcResolvedInput("dp-input", "dp-input", capacity), new IcResolvedInput("tp-input", "tp-input", 0x37000)], [], []);

        (IcCompiledRulePlan _, IcPublishedPlanAdmission admission) = Assert.IsType<
            IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success>(
                IcPublishedPlanBinding.CompileMapBound(route, declaration, catalog, IcOverlayCandidate.Adopt(selection), request)).Value;

        Assert.Null(admission.Binding);
        Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch, Assert.IsType<IcPublishedPlanRefusal>(admission.Refusal).Kind);
    }
}
