// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Preserves the published template gate while overlay adoption remains an in-memory candidate.</summary>
public sealed partial class IcPublishedPlanBindingTests
{
    /// <summary>A published overlay pin cannot admit a changed contributor contract.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-standard-merge-256k", 0x40000)]
    [InlineData("NT51951", "nt51951-standard-merge-512k", 0x80000)]
    public void OverlayPinCannotAdmitChangedContributor(string icId, string mapId, long capacity)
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

        selection = selection with
        {
            Plan = selection.Plan with
            {
                Steps = [selection.Plan.Steps[0] with { OverlaySources = [selection.Plan.Steps[0].OverlaySources[0]] }],
            },
        };

        (IcCompiledRulePlan _, IcPublishedPlanAdmission admission) = Assert.IsType<
            IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success>(
                IcPublishedPlanBinding.CompileMapBound(route, declaration, catalog, selection, request)).Value;

        Assert.Null(admission.Binding);
        Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch, Assert.IsType<IcPublishedPlanRefusal>(admission.Refusal).Kind);
    }

    /// <summary>Every adopted route binds its measured canonical template, including routes with closed public gates.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-standard-merge-256k", 0x40000)]
    [InlineData("NT51950", "nt51950-standard-merge-512k", 0x80000)]
    [InlineData("NT51950", "nt51950-standard-merge-1024k", 0x100000)]
    [InlineData("NT51951", "nt51951-standard-merge-256k", 0x40000)]
    [InlineData("NT51951", "nt51951-standard-merge-512k", 0x80000)]
    [InlineData("NT51951", "nt51951-standard-merge-1024k", 0x100000)]
    public void OverlayTemplatePinMatchesDeclaredCanonicalPlan(string icId, string mapId, long capacity)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(mapId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcPublishedRoute route = Assert.Single(catalog.PublishedRoutes, row =>
            row.Publication.Axes.IcId == icId && row.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge &&
            row.Publication.Axes.MapVariant == mapId);
        IcCatalogSelectionDeclaration declaration = Assert.Single(route.Publication.Selections, static selection => !selection.Facts.ContainsKey("ldc-input"));
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, icId, declaration.BindingId, declaration.Facts)).Value;
        IcRuleCompileRequest request = new(
            [new IcResolvedInput("dp-input", "dp-input", capacity), new IcResolvedInput("tp-input", "tp-input", 0x37000)], [], []);

        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(catalog, selection, request)).Value;
        string fingerprint = CompiledComposition.FingerprintRulePlan(compiled.Plan);

        TestContext.Current.TestOutputHelper?.WriteLine($"overlay-template | {route.RouteId} | {fingerprint}");
        Assert.Equal(declaration.V2PlanFingerprint, fingerprint);
    }

    /// <summary>Long TP cannot use preservation evidence to bypass a wrong template pin.</summary>
    [Theory]
    [InlineData("NT51950", "nt51950-standard-merge-256k", 0x40000)]
    [InlineData("NT51950", "nt51950-standard-merge-512k", 0x80000)]
    [InlineData("NT51950", "nt51950-standard-merge-1024k", 0x100000)]
    [InlineData("NT51951", "nt51951-standard-merge-256k", 0x40000)]
    [InlineData("NT51951", "nt51951-standard-merge-512k", 0x80000)]
    [InlineData("NT51951", "nt51951-standard-merge-1024k", 0x100000)]
    public void LongTpOverlayRejectsWrongTemplatePin(string icId, string mapId, long capacity)
    {
        ArgumentNullException.ThrowIfNull(icId);
        ArgumentNullException.ThrowIfNull(mapId);
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcPublishedRoute route = Assert.Single(catalog.PublishedRoutes, row =>
            row.Publication.Axes.IcId == icId && row.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge &&
            row.Publication.Axes.MapVariant == mapId);
        IcCatalogSelectionDeclaration declaration = Assert.Single(route.Publication.Selections, static selection => !selection.Facts.ContainsKey("ldc-input")) with
        {
            V2PlanFingerprint = new string('0', 64),
        };
        route = route with { Publication = route.Publication with { Selections = [declaration] } };
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(
            IcRuleSelector.Select(catalog, icId, declaration.BindingId, declaration.Facts)).Value;
        IcRuleCompileRequest request = new(
            [new IcResolvedInput("dp-input", "dp-input", capacity), new IcResolvedInput("tp-input", "tp-input", 0x110000)], [], []);

        IcPublishedPlanAdmission admission = Assert.IsType<
            IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanAdmission Admission)>.Success>(
                IcPublishedPlanBinding.CompileMapBound(route, declaration, catalog, selection, request)).Value.Admission;

        Assert.Null(admission.Binding);
        Assert.Equal(IcPublishedPlanRefusalKind.FingerprintMismatch, Assert.IsType<IcPublishedPlanRefusal>(admission.Refusal).Kind);
    }

}
