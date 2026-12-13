// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using System.Collections.Immutable;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Compares all published IC associations and complete provenance with the V2 product.</summary>
public sealed class IcRouteDeclarationTests(IcCatalogBaselineFixture fixture) : IClassFixture<IcCatalogBaselineFixture>
{
    /// <summary>Every canonical route is independently compared with its current product.</summary>
    public static TheoryData<string> Routes => CreateRoutes();

    /// <summary>Every profile version, promotion blocker and evidence reference equals the V2 product.</summary>
    [Theory]
    [MemberData(nameof(Routes))]
    public void PublishedProfileProvenanceEqualsV2Product(string routeId)
    {
        IcCatalogProductRoute expected = Assert.Single(fixture.Baseline.Routes, route => route.Identity.RouteId == routeId);
        IcPublishedRoute actual = Assert.Single(fixture.Catalog.PublishedRoutes, route => route.RouteId == routeId);

        Assert.Equal(expected.Profiles.Select(static profile => profile.ProfileId),
            actual.Profiles.Select(static profile => profile.ProfileId));
        Assert.All(expected.Profiles, profile => AssertProfile(profile,
            Assert.Single(actual.Profiles, declaration => declaration.ProfileId == profile.ProfileId)));
    }

    /// <summary>The tree covers exactly the published routes and preserves every alternative selection.</summary>
    [Fact]
    public void DeclarationMembershipEqualsCanonicalPolicy()
    {
        Assert.Equal(94, fixture.Catalog.PublishedRoutes.Length);
        Assert.Equal(118, fixture.Catalog.PublishedRoutes.Sum(static route => route.Publication.Selections.Length));
        Assert.Equal(8, fixture.Catalog.PublishedRoutes.Count(static route => route.Publication.Selections.Length == 2));
        Assert.Equal(fixture.Policy.Routes.Select(static row => row.Identity.RouteId).Order(StringComparer.Ordinal),
            fixture.Catalog.PublishedRoutes.Select(static row => row.RouteId).Order(StringComparer.Ordinal));
    }

    /// <summary>The one-argument source obtains each association without an injected scripts inventory.</summary>
    [Fact]
    public void DefaultSourceUsesTheDeclaredAssociation()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, diagnosticPolicy: DiagnosticPolicy());

        Assert.All(fixture.Policy.Routes, row =>
        {
            IcCatalogRouteFacts actual = source.ReadRuntimeSelections(row.Identity).Require();
            IcPublishedRoute expected = Assert.Single(fixture.Catalog.PublishedRoutes,
                declaration => declaration.RouteId == row.Identity.RouteId);
            Assert.Equal(expected.Publication.Selections.Length, actual.Selections.Length);
            Assert.Same(actual, source.ReadRuntimeSelections(row.Identity).Require());
            IcRuleCatalog catalog = source.Catalog.Require();
            IcPublishedRoute route = Assert.Single(catalog.PublishedRoutes, declaration => declaration.RouteId == row.Identity.RouteId);
            Assert.All(actual.Selections, (facts, index) =>
            {
                Assert.Same(catalog, facts.SourceCatalog);
                Assert.Same(route.Publication.Selections[index], facts.Declaration);
                Assert.Same(facts.Selection, source.Publication.SelectDynamicDeclaration(
                    row.Identity, facts.Declaration, facts.Declaration.Facts, out _).Require());
            });
        });
    }

    /// <summary>Incomplete runtime products cannot count as equal, even when their association is complete.</summary>
    [Fact]
    public void RuntimeProductsPinEveryRemainingRefusalWithoutClaimingParity()
    {
        ImmutableArray<BuiltInFirmwareSourceRefusal> refusals = IcRuntimeSourceTests.ObserveRefusals(new IcBuiltInFirmwareSource(BuiltInIcTreeSource.Instance), fixture.Policy);

        // All seven static and 87 dynamic products now have declared runtime publications.
        Assert.Empty(refusals);
        Assert.Equal(94, fixture.Policy.Routes.Count - refusals.Length);
        Assert.DoesNotContain(refusals, static refusal => refusal.CatalogIssue?.Code == IcCatalogIssueCode.UnknownIntegrity);
        Assert.Equal(0, refusals.Count(static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.MissingFact));
        Assert.Equal(0, refusals.Count(static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.CompilationRejected));
        Assert.All(refusals, static refusal => Assert.Null(refusal.CatalogIssue));
    }

    /// <summary>Removing the production integrity gate diagnostically still does not establish parity.</summary>
    [Fact]
    public void DiagnosticIntegrityAllowanceCannotCountAsAnEqualRuntimeProduct()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, diagnosticPolicy: DiagnosticPolicy());

        ImmutableArray<BuiltInFirmwareSourceRefusal> refusals = IcRuntimeSourceTests.ObserveRefusals(source, fixture.Policy);

        Assert.Empty(refusals);
        Assert.All(refusals, static refusal => Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind));
        Assert.Equal(0, refusals.Count(static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.MissingFact));
        Assert.Equal(0, refusals.Count(static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.CompilationRejected));
        Assert.Equal(94, fixture.Policy.Routes.Count - refusals.Length);
        Assert.DoesNotContain(refusals, static refusal => refusal.CatalogIssue?.Code == IcCatalogIssueCode.UnknownIntegrity);
        Assert.All(refusals, static refusal => Assert.Null(refusal.CatalogIssue));
    }

    /// <summary>Declared preservation admits DP/TP facts but neither policy can publish missing metadata.</summary>
    [Fact]
    public void DeclaredPreservationStillRefusesAnIncompleteRuntimeProduct()
    {
        CapabilityRouteIdentity identity = new("NT51950", ExperienceIds.StandardMerge, "selector-free", "nt51950-standard-merge-512k");
        IcBuiltInFirmwareSource production = new(BuiltInIcTreeSource.Instance);
        IcBuiltInFirmwareSource diagnostic = new(BuiltInIcTreeSource.Instance, diagnosticPolicy: DiagnosticPolicy());
        IcPublishedRoute row = Assert.Single(fixture.Catalog.PublishedRoutes, route => route.RouteId == identity.RouteId);
        IcPublishedProfile profile = Assert.Single(row.Profiles);
        IcPublishedRoute incomplete = row with { Profiles = [profile with { MetadataPlan = [] }] };

        IcCatalogRouteFacts preserved = Assert.IsType<BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Available>(
            production.ReadRuntimeSelections(identity)).Value;
        IcCatalogRouteFacts allowed = diagnostic.ReadRuntimeSelections(identity).Require();
        _ = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Available>(
            diagnostic.Publication.ReadMapBoundDynamicPublication(identity, (row, allowed)));
        BuiltInFirmwareSourceResult<CanonicalDynamicRoute> result =
            diagnostic.Publication.ReadMapBoundDynamicPublication(identity, (incomplete, allowed));

        Assert.Equal("preserve", Assert.Single(Assert.Single(preserved.Selections).Layout.Integrity,
            static integrity => integrity.Id == "header-crc").Kind);
        Assert.Contains(allowed.Selections, static selection =>
            selection.Layout.Integrity.Any(static integrity => integrity.Kind == "preserve"));
        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(result).Refusal;
        Assert.Equal(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.MissingFact,
            "Dynamic.MapBound.ExactProfileAndSource"), refusal);
    }

    private CanonicalCapabilityPolicySnapshot DiagnosticPolicy()
    {
        return fixture.Policy with
        {
            Routes = [.. fixture.Policy.Routes.Select(static row => row with
            {
                Publication = new PinnedCapabilityDecision<CapabilityPublicationStatus>(row.Publication.DecisionId,
                    row.Identity.RouteId, row.CapabilityFingerprint, CapabilityPublicationStatus.TestOnly,
                    row.Publication.SourceReference),
            })],
        };
    }

    private static void AssertProfile(IcCatalogProductProfile expected, IcPublishedProfile actual)
    {
        Assert.Equal(expected.ProfileVersion, actual.ProfileVersion);
        Assert.Equal(expected.EvidenceRefs, actual.EvidenceRefs);
        Assert.Equal(expected.Promotion.Stage.ToString(), Token(actual.Promotion.Stage), ignoreCase: true);
        Assert.Equal(expected.Promotion.Blockers.Count, actual.Promotion.Blockers.Length);
        Assert.All(expected.Promotion.Blockers, blocker =>
        {
            IcPublishedBlocker declaration = Assert.Single(actual.Promotion.Blockers,
                item => item.BlockerId == blocker.BlockerId);
            Assert.Equal(blocker.Kind.ToString(), Token(declaration.Kind), ignoreCase: true);
            Assert.Equal(blocker.Reason, declaration.Reason);
            Assert.Equal(blocker.EvidenceRefs, declaration.EvidenceRefs);
        });
    }

    private static string Token(string value)
    {
        return value.Replace("-", string.Empty, StringComparison.Ordinal);
    }

    private static TheoryData<string> CreateRoutes()
    {
        TheoryData<string> routes = [];
        foreach (CanonicalCapabilityPolicyRoute route in BuiltInCanonicalCapabilityPolicy.Load().Routes)
        {
            routes.Add(route.Identity.RouteId);
        }
        return routes;
    }
}
