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
    /// <summary>A failed catalog projection identifies the route at its declaration site.</summary>
    [Fact]
    public void RejectedCatalogSelectionReportsTheLocatedRoute()
    {
        IcRuleCatalog empty = new([], [], []);
        IcPublishedRoute route = Route(string.Empty);
        SourceMark mark = new(3, 5, "catalog/synthetic.yaml");

        IcBindingException failure = Assert.Throws<IcBindingException>(() => new IcRuleCatalog(empty, [(route, mark)]));

        Assert.Equal(new IcFileError(IcFileErrorCode.InvalidField, mark, route.RouteId), failure.Error);
    }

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
        CapabilityRouteIdentity identity = new("NT51919", ExperienceIds.StandardMerge,
            "selector-free", "nt51919-standard-merge-256k");
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, compileStaticPlan: CompileChangedPlan);
        IcPublishedRoute route = source.Catalog.Require().PublishedRoutes.First(row => row.RouteId == identity.RouteId);

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused>(
            source.ReadCompiledRoute(identity)).Refusal;

        IcPublishedPlanRefusal expected = Assert.IsType<IcPublishedPlanRefusal>(IcPublishedPlanBinding.Admit(
            route, route.Publication.Selections[0], Plan(1)).Refusal);
        Assert.Equal(expected, Assert.IsType<IcPublishedPlanRefusal>(refusal.PlanBindingRefusal));

        static IcFileResult<IcCompiledRulePlan> CompileChangedPlan(
            IcRuleCatalog catalog, IcRuleSelection selection, IcRuleCompileRequest request)
        {
            IcCompiledRulePlan compiled = Assert.IsType<IcFileResult<IcCompiledRulePlan>.Success>(
                IcRuleCompiler.Compile(catalog, selection, request)).Value;
            return new IcFileResult<IcCompiledRulePlan>.Success(compiled with { Plan = Plan(1) });
        }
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
