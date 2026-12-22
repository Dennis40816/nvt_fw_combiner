// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises the ADR 0087 equality exception while retaining the original unknown facts.</summary>
public sealed class IcPublishedPlanIntegrityTests(IcCatalogBaselineFixture fixture) : IClassFixture<IcCatalogBaselineFixture>
{
    /// <summary>An equal declared plan admits unknown facts and records the exception without changing policy identity.</summary>
    [Fact]
    public void EqualPlanRecordsExceptionAndKeepsUnknownFacts()
    {
        (IcCatalogProjection projection, CanonicalCapabilityPolicySnapshot policy, IcPublishedRoute route) = UnknownRoute();
        CompositionPlan plan = SyntheticPlan();
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0] with
        {
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(plan),
        };
        IcPublishedRoute declared = route with { Publication = route.Publication with { Selections = [declaration] } };
        IcPublishedPlanBinding binding = Assert.IsType<IcPublishedPlanBinding>(
            IcPublishedPlanBinding.Admit(declared, declaration, plan, projection.Routes[0].Selections[0].SelectionFacts, fixture.Catalog).Binding);

        IcCatalogPolicyProjectionResult actual = IcCatalogPolicyProjection.Join(projection, policy, [binding]);

        Assert.True(actual.Succeeded);
        IcPolicyBoundCatalogRoute published = Assert.Single(actual.Routes);
        Assert.True(published.UsesAcceptedPlanIntegrityException);
        Assert.Same(policy.Routes[0], published.Policy);
        Assert.Same(projection.Routes[0], published.Facts);
        Assert.Equal("unknown", Assert.Single(published.Facts.Selections[0].Layout.Integrity,
            static integrity => integrity.Id == "header-crc").Kind);
        Assert.Same(binding, Assert.Single(published.PlanBindings));
    }

    /// <summary>A missing equality proof preserves the typed unknown-integrity refusal.</summary>
    [Fact]
    public void UnknownWithoutPlanBindingStaysRefused()
    {
        (IcCatalogProjection projection, CanonicalCapabilityPolicySnapshot policy, _) = UnknownRoute();

        IcCatalogPolicyProjectionResult actual = IcCatalogPolicyProjection.Join(projection, policy);

        Assert.False(actual.Succeeded);
        Assert.Empty(actual.Routes);
        Assert.Equal(IcCatalogIssueCode.UnknownIntegrity, Assert.Single(actual.Issues).Code);
    }

    /// <summary>Even an equal plan from another route cannot provide this route's exception.</summary>
    [Fact]
    public void EqualPlanFromAnotherRouteCannotAdmitUnknown()
    {
        (IcCatalogProjection projection, CanonicalCapabilityPolicySnapshot policy, IcPublishedRoute route) = UnknownRoute();
        CompositionPlan plan = SyntheticPlan();
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0] with
        {
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(plan),
        };
        IcPublishedRoute other = route with
        {
            RouteId = "another-route",
            Publication = route.Publication with { Selections = [declaration] },
        };
        IcPublishedPlanBinding binding = Assert.IsType<IcPublishedPlanBinding>(
            IcPublishedPlanBinding.Admit(other, declaration, plan, projection.Routes[0].Selections[0].SelectionFacts, fixture.Catalog).Binding);

        IcCatalogPolicyProjectionResult actual = IcCatalogPolicyProjection.Join(projection, policy, [binding]);

        Assert.False(actual.Succeeded);
        Assert.Equal(IcCatalogIssueCode.UnknownIntegrity, Assert.Single(actual.Issues).Code);
    }

    /// <summary>Every alternative selection requires its own equality proof.</summary>
    [Fact]
    public void OneBoundSelectionCannotAdmitAnotherUnknownSelection()
    {
        (IcCatalogProjection projection, CanonicalCapabilityPolicySnapshot policy, IcPublishedRoute route) = UnknownRoute();
        CompositionPlan plan = SyntheticPlan();
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0] with
        {
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(plan),
        };
        IcPublishedRoute declared = route with { Publication = route.Publication with { Selections = [declaration] } };
        IcPublishedPlanBinding binding = Assert.IsType<IcPublishedPlanBinding>(
            IcPublishedPlanBinding.Admit(declared, declaration, plan, projection.Routes[0].Selections[0].SelectionFacts, fixture.Catalog).Binding);
        IcCatalogRouteFacts facts = projection.Routes[0];
        IcCatalogSelectedFacts extra = facts.Selections[0] with
        {
            Identity = facts.Selections[0].Identity with { BindingId = "unbound-alternative" },
        };
        IcCatalogProjection alternatives = projection with
        {
            Routes = [facts with { Selections = [facts.Selections[0], extra] }],
        };

        IcCatalogPolicyProjectionResult actual = IcCatalogPolicyProjection.Join(alternatives, policy, [binding]);

        Assert.False(actual.Succeeded);
        Assert.Equal(IcCatalogIssueCode.UnknownIntegrity, Assert.Single(actual.Issues).Code);
    }

    /// <summary>An old equality proof cannot be replayed against another captured source snapshot.</summary>
    [Fact]
    public void EqualityProofCannotCrossSourceSnapshots()
    {
        (IcCatalogProjection projection, CanonicalCapabilityPolicySnapshot policy, IcPublishedRoute route) = UnknownRoute();
        CompositionPlan plan = SyntheticPlan();
        IcCatalogSelectionDeclaration declaration = route.Publication.Selections[0] with
        {
            V2PlanFingerprint = CompiledComposition.FingerprintRulePlan(plan),
        };
        IcPublishedRoute declared = route with { Publication = route.Publication with { Selections = [declaration] } };
        IcPublishedPlanBinding binding = Assert.IsType<IcPublishedPlanBinding>(IcPublishedPlanBinding.Admit(
            declared, declaration, plan, projection.Routes[0].Selections[0].SelectionFacts, fixture.Catalog).Binding);
        IcRuleCatalog anotherCapture = IcRuleRouteComparisonFixture.LoadFreshCatalog();
        IcPublishedRoute anotherRoute = anotherCapture.PublishedRoutes.First(row => row.RouteId == route.RouteId);
        IcCatalogProjection anotherProjection = ProjectUnknown(anotherCapture, anotherRoute);

        IcCatalogPolicyProjectionResult actual = IcCatalogPolicyProjection.Join(anotherProjection, policy, [binding]);

        Assert.False(actual.Succeeded);
        Assert.Equal(IcCatalogIssueCode.UnknownIntegrity, Assert.Single(actual.Issues).Code);
    }

    private (IcCatalogProjection Projection, CanonicalCapabilityPolicySnapshot Policy, IcPublishedRoute Route) UnknownRoute()
    {
        IcPublishedRoute route = fixture.Catalog.PublishedRoutes.First(static row =>
            row.Publication.Axes.IcId == "NT51950" && row.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge &&
            row.Publication.Axes.MapVariant == "nt51950-standard-merge-512k");
        IcCatalogProjection projection = ProjectUnknown(fixture.Catalog, route);
        Assert.Equal("unknown", Assert.Single(projection.Routes[0].Selections[0].Layout.Integrity,
            static integrity => integrity.Id == "header-crc").Kind);
        CanonicalCapabilityPolicyRoute policy = fixture.Policy.Routes.First(row => row.Identity.RouteId == route.RouteId);
        Assert.Equal(CapabilityPublicationStatus.Supported, policy.Publication.Value);
        return (projection, fixture.Policy with { Routes = [policy] }, route);
    }

    private static IcCatalogProjection ProjectUnknown(IcRuleCatalog catalog, IcPublishedRoute route)
    {
        IcCatalogProjection projection = Assert.IsType<IcCatalogProjection>(
            IcCatalogProjector.Project(catalog, [route.Publication]).Projection);
        IcCatalogRouteFacts facts = Assert.Single(projection.Routes);
        IcCatalogSelectedFacts selection = Assert.Single(facts.Selections);
        IcIntegrity unknown = Assert.Single(catalog.Ics[selection.Identity.Document.SourcePath]
            .Layouts[selection.Identity.LayoutId].Integrity, static integrity => integrity.Id == "header-crc");
        Assert.Equal("unknown", unknown.Kind);
        IcCatalogSelectedFacts unknownSelection = selection with
        {
            Layout = selection.Layout with { Integrity = [unknown] },
        };
        return projection with { Routes = [facts with { Selections = [unknownSelection] }] };
    }

    private static CompositionPlan SyntheticPlan()
    {
        return new CompositionPlan([ImageInitialization.Blank(CompositionAddressSpaceIds.OutputImage, 1, 0)],
            CompositionAddressSpaceIds.OutputImage, [new AddressSpace(CompositionAddressSpaceIds.OutputImage,
                1, AddressSpaceMutability.Mutable)], []);
    }
}
