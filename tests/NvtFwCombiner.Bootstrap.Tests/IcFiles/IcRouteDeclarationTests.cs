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
        Assert.Equal(99, fixture.Catalog.PublishedRoutes.Sum(static route => route.Publication.Selections.Length));
        Assert.Equal(5, fixture.Catalog.PublishedRoutes.Count(static route => route.Publication.Selections.Length == 2));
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
            Assert.Equal(Assert.Single(fixture.Catalog.PublishedRoutes,
                declaration => declaration.RouteId == row.Identity.RouteId).Publication.Selections.Length, actual.Selections.Length);
        });
    }

    /// <summary>Incomplete runtime products cannot count as equal, even when their association is complete.</summary>
    [Fact]
    public void RuntimeProductsPinEveryRemainingRefusalWithoutClaimingParity()
    {
        ImmutableArray<BuiltInFirmwareSourceRefusal> refusals = RuntimeRefusals(new IcBuiltInFirmwareSource(BuiltInIcTreeSource.Instance));

        // Derived by reading both diffs: static publishes 10; dynamic publishes 62 CtrlRAM + 10 General Merge + 1 General Replace.
        // Static's 74 MissingFact minus 62 CtrlRAM and 1 General Replace leaves 11; its 10 General Merge CompilationRejected become zero.
        // Both censuses below expect 83 available and no UnknownIntegrity; the host must prove these source-derived counts by execution.
        Assert.Equal(11, refusals.Length);
        Assert.Equal(83, fixture.Policy.Routes.Count - refusals.Length);
        Assert.DoesNotContain(refusals, static refusal => refusal.CatalogIssue?.Code == IcCatalogIssueCode.UnknownIntegrity);
        Assert.Equal(11, refusals.Count(static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.MissingFact));
        Assert.Equal(0, refusals.Count(static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.CompilationRejected));
        Assert.All(refusals, static refusal => Assert.Null(refusal.CatalogIssue));
    }

    /// <summary>Removing the production integrity gate diagnostically still does not establish parity.</summary>
    [Fact]
    public void DiagnosticIntegrityAllowanceCannotCountAsAnEqualRuntimeProduct()
    {
        IcBuiltInFirmwareSource source = new(BuiltInIcTreeSource.Instance, diagnosticPolicy: DiagnosticPolicy());

        ImmutableArray<BuiltInFirmwareSourceRefusal> refusals = RuntimeRefusals(source);

        Assert.Equal(11, refusals.Length);
        Assert.All(refusals, static refusal => Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind));
        Assert.Equal(11, refusals.Count(static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.MissingFact));
        Assert.Equal(0, refusals.Count(static refusal => refusal.Kind == BuiltInFirmwareSourceRefusalKind.CompilationRejected));
        Assert.Equal(83, fixture.Policy.Routes.Count - refusals.Length);
        Assert.DoesNotContain(refusals, static refusal => refusal.CatalogIssue?.Code == IcCatalogIssueCode.UnknownIntegrity);
        Assert.All(refusals, static refusal => Assert.Null(refusal.CatalogIssue));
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

    private ImmutableArray<BuiltInFirmwareSourceRefusal> RuntimeRefusals(IcBuiltInFirmwareSource source)
    {
        BuiltInFirmwareCatalogBindings baseline = new V2BuiltInFirmwareSource().CreateCatalogBindings().Require();
        ImmutableArray<BuiltInFirmwareSourceRefusal>.Builder refusals = ImmutableArray.CreateBuilder<BuiltInFirmwareSourceRefusal>();
        foreach (CanonicalCapabilityPolicyRoute route in fixture.Policy.Routes)
        {
            if (route.Identity.WorkflowId is ExperienceIds.CtrlRamReplace or ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace)
            {
                _ = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Available>(source.ReadDynamicRoute(route.Identity));
                continue;
            }
            if (!baseline.IsDynamicRoute(route.Identity))
            {
                _ = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available>(source.ReadCompiledRoute(route.Identity));
                continue;
            }
            BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused>(
                source.ReadDynamicRoute(route.Identity)).Refusal;
            Assert.Null(IcContractStructuralComparer.FirstDifference(IcRuntimeSourceTests.ExpectedRefusal(route.Identity), refusal, "Refusal"));
            refusals.Add(refusal);
        }
        return refusals.ToImmutable();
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
