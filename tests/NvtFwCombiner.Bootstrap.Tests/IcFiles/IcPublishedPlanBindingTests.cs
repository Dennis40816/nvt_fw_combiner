// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Checks exact executable-plan admission without assigning support or changing integrity.</summary>
public sealed partial class IcPublishedPlanBindingTests
{
    /// <summary>A required but ungenerated fingerprint refuses and retains both comparison values.</summary>
    [Fact]
    public void UngeneratedDeclarationRetainsExpectedAndActualInTypedRefusal()
    {
        CompositionPlan plan = Plan(1);
        IcPublishedRoute route = Route(string.Empty);

        IcPublishedPlanAdmission actual = IcPublishedPlanBinding.Admit(route, route.Publication.Selections[0], plan);

        Assert.Null(actual.Binding);
        Assert.Equal(new IcPublishedPlanRefusal(IcPublishedPlanRefusalKind.MissingFingerprint, "route", "ic/synthetic.yaml",
            "binding", "layout", "plan", string.Empty, CompiledComposition.FingerprintRulePlan(plan)), actual.Refusal);
    }

    /// <summary>A changed initializer capacity cannot reuse a previously declared executable plan.</summary>
    [Fact]
    public void ChangedPlanRetainsRouteSelectionExpectedAndActualInTypedRefusal()
    {
        string expected = CompiledComposition.FingerprintRulePlan(Plan(1));
        IcPublishedRoute route = Route(expected);
        CompositionPlan changed = Plan(2);

        IcPublishedPlanAdmission actual = IcPublishedPlanBinding.Admit(route, route.Publication.Selections[0], changed);

        Assert.Null(actual.Binding);
        Assert.Equal(new IcPublishedPlanRefusal(IcPublishedPlanRefusalKind.FingerprintMismatch, "route", "ic/synthetic.yaml",
            "binding", "layout", "plan", expected, CompiledComposition.FingerprintRulePlan(changed)), actual.Refusal);
    }

    /// <summary>Only a selection contained in the declared route can bind an equal plan.</summary>
    [Fact]
    public void UndeclaredSelectionCannotReuseAnEqualPlan()
    {
        CompositionPlan plan = Plan(1);
        IcPublishedRoute route = Route(CompiledComposition.FingerprintRulePlan(plan));
        IcCatalogSelectionDeclaration changed = route.Publication.Selections[0] with { BindingId = "other-binding" };

        IcPublishedPlanAdmission actual = IcPublishedPlanBinding.Admit(route, changed, plan);

        Assert.Null(actual.Binding);
        Assert.Equal(IcPublishedPlanRefusalKind.SelectionNotDeclared, Assert.IsType<IcPublishedPlanRefusal>(actual.Refusal).Kind);
    }

    /// <summary>An exact declaration binds through the canonical plan serializer.</summary>
    [Fact]
    public void ExactPlanBindsTheDeclaredSelection()
    {
        CompositionPlan plan = Plan(1);
        IcPublishedRoute route = Route(CompiledComposition.FingerprintRulePlan(plan));

        IcPublishedPlanAdmission actual = IcPublishedPlanBinding.Admit(route, route.Publication.Selections[0], plan);

        Assert.Null(actual.Refusal);
        IcPublishedPlanBinding binding = Assert.IsType<IcPublishedPlanBinding>(actual.Binding);
        Assert.Same(route, binding.Route);
        Assert.Same(route.Publication.Selections[0], binding.Selection);
        // Independently encoded v1 fields for a one-byte blank output with no operations.
        Assert.Equal("ff7287527ac239ef617d4ce5b26bc55a85585c482642831dc63fc9e06728730f", binding.PlanFingerprint);
        Assert.Equal(CompiledComposition.FingerprintRulePlan(plan), binding.PlanFingerprint);
    }

    /// <summary>The source retains the complete typed plan comparison produced by the binding owner.</summary>
    [Fact]
    public void SourceRetainsTheCompletePlanComparisonRefusal()
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcPublishedRoute route = catalog.PublishedRoutes.First(static row => row.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge);
        IcCatalogRouteAxes axes = route.Publication.Axes;
        CapabilityRouteIdentity identity = new(axes.IcId, axes.WorkflowId,
            axes.IcCountVariant, axes.MapVariant);
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance);
        IcRuleCompileRequest request = new([new IcResolvedInput("source-1", "source", 1)],
            [new ExplicitMapping("synthetic-mapping", 1, ExplicitMappingOperationKind.CopyRange, "source-1",
                new ByteRange(0, 1), CompositionAddressSpaceIds.OutputImage, new ByteRange(0, 1),
                OverlapPolicy.Reject, 1, "Synthetic adapter comparison")], []);
        IcRuleSelection selected = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.Select(
            catalog, identity.IcId, route.Publication.Selections[0].BindingId, route.Publication.Selections[0].Facts)).Value;
        IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
            IcRuleCompiler.Compile(catalog, selected, request)).Value;
        IcPublishedPlanRefusal expected = Assert.IsType<IcPublishedPlanRefusal>(IcPublishedPlanBinding.Admit(
            route, route.Publication.Selections[0], compiled.Plan, selected.Facts).Refusal);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused>(
            source.CompilePublishedPlanBinding(identity, route.Publication.Selections[0], request)).Refusal;

        IcPublishedPlanRefusal binding = Assert.IsType<IcPublishedPlanRefusal>(refusal.PlanBindingRefusal);
        Assert.Equal(expected, binding);
    }

    /// <summary>Canonical selector defaults are retained independently of the authored declaration facts.</summary>
    [Fact]
    public void BindingRetainsSelectorExpandedFacts()
    {
        CompositionPlan plan = Plan(1);
        IcPublishedRoute route = Route(CompiledComposition.FingerprintRulePlan(plan));
        ImmutableDictionary<string, IcFactValue> expanded = route.Publication.Selections[0].Facts
            .Add("option.synthetic", IcFactValue.String("enabled"));

        IcPublishedPlanAdmission actual = IcPublishedPlanBinding.Admit(route, route.Publication.Selections[0], plan, expanded);

        Assert.Same(expanded, Assert.IsType<IcPublishedPlanBinding>(actual.Binding).SelectionFacts);
        Assert.Empty(route.Publication.Selections[0].Facts);
    }

    private static CompositionPlan Plan(long capacity)
    {
        return new CompositionPlan([ImageInitialization.Blank(CompositionAddressSpaceIds.OutputImage, capacity, 0)],
            CompositionAddressSpaceIds.OutputImage, [new AddressSpace(CompositionAddressSpaceIds.OutputImage,
                capacity, AddressSpaceMutability.Mutable)], []);
    }

    private static IcPublishedRoute Route(string fingerprint)
    {
        IcCatalogSelectionDeclaration selection = new("ic/synthetic.yaml", "binding", "layout", "plan",
            [])
        {
            V2PlanFingerprint = fingerprint,
        };
        return new IcPublishedRoute("route", new IcCatalogRoutePublication(
            new IcCatalogRouteAxes("SYNTHETIC", ExperienceIds.StandardMerge, "selector-free", "map"), [selection]), [], [], []);
    }
}
