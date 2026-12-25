// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

/// <summary>Exercises the runtime admission guards without host registration.</summary>
public sealed partial class IcPublishedPlanBindingTests
{
    /// <summary>Request length replaces the sample length and retains expanded facts.</summary>
    [Fact]
    public void RuntimeOutputUsesTheRequestedLength()
    {
        (IcRuleCatalog catalog, IcPublishedRoute route, IcCatalogSelectionDeclaration declaration) = RuntimeCase();
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);
        ImmutableDictionary<string, IcFactValue> facts = ImmutableDictionary<string, IcFactValue>.Empty
            .Add("setting.requested-output-length", IcFactValue.String("0x8"));
        (IcCompiledRulePlan plan, IcPublishedPlanBinding binding) = AssertRuntimeSuccess(IcPublishedPlanBinding.Admit(
            route, declaration, catalog, source, new IcRuntimePlanAuthority(IcRuntimePlanKind.Logical, source.TreeDigest, route.RouteId),
            RuntimeRequest(8, 0), facts)).Value;
        Assert.Equal(8, plan.Plan.OutputInitialization.Capacity);
        Assert.Equal(declaration.Facts.SetItems(facts), binding.SelectionFacts);
    }

    /// <summary>A mapping must fit the requested output even when the declaration sample is larger.</summary>
    [Fact]
    public void RuntimeMappingCannotExceedRequestedLength()
    {
        (IcRuleCatalog catalog, IcPublishedRoute route, IcCatalogSelectionDeclaration declaration) = RuntimeCase();
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);
        IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
            IcPublishedPlanBinding.Admit(route, declaration, catalog, source,
                new IcRuntimePlanAuthority(IcRuntimePlanKind.Logical, source.TreeDigest, route.RouteId), RuntimeRequest(3, 0),
                ImmutableDictionary<string, IcFactValue>.Empty.Add("setting.requested-output-length", IcFactValue.String("0x2")))).Error;
        Assert.Equal("profile.v2.logical.target-out-of-bounds", error.Subject);
    }

    /// <summary>An undeclared key is refused even when its value repeats a declaration fact.</summary>
    [Fact]
    public void RuntimeFactsCannotOverrideAnUndeclaredKey()
    {
        (IcRuleCatalog catalog, IcPublishedRoute route, IcCatalogSelectionDeclaration declaration) = RuntimeCase();
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);
        IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
            IcPublishedPlanBinding.Admit(route, declaration, catalog, source,
                new IcRuntimePlanAuthority(IcRuntimePlanKind.Logical, source.TreeDigest, route.RouteId), RuntimeRequest(1, 0),
                declaration.Facts.Remove("setting.requested-output-length"))).Error;
        Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
        Assert.Equal("profile.v2.selection.stale", error.Subject);
    }

    /// <summary>A tree and kind cannot authorize a different published route.</summary>
    [Fact]
    public void RuntimeAuthorityCannotCrossRoutes()
    {
        (IcRuleCatalog catalog, IcPublishedRoute route, IcCatalogSelectionDeclaration declaration) = RuntimeCase();
        IcPublishedRoute other = catalog.PublishedRoutes.First(row => row.RouteId != route.RouteId &&
            row.Publication.Axes.WorkflowId == ExperienceIds.GeneralMerge);
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);
        IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(
            IcPublishedPlanBinding.Admit(route, declaration, catalog, source,
                new IcRuntimePlanAuthority(IcRuntimePlanKind.Logical, source.TreeDigest, other.RouteId), RuntimeRequest(1, 0))).Error;
        Assert.Equal(IcFileErrorCode.InvalidCompilation, error.Code);
        Assert.Equal("capability.compilation.source-mismatch", error.Subject);
    }

    /// <summary>Request overload, declared route kind and admitted authority must agree.</summary>
    [Theory]
    [InlineData(ExperienceIds.CtrlRamReplace, true, false, 2)]
    [InlineData(ExperienceIds.GeneralMerge, false, true, 0)]
    [InlineData(ExperienceIds.CtrlRamReplace, false, true, 1)]
    [InlineData(ExperienceIds.CtrlRamReplace, false, false, 2)]
    [InlineData(ExperienceIds.StandardMerge, false, false, 1)]
    [InlineData(ExperienceIds.AbMerge, false, false, 1)]
    public void RuntimeRouteAndRequestGuardsStayClosed(string workflow, bool composite, bool bankRequest, int kind)
    {
        IcRuleCatalog catalog = IcRuleRouteComparisonFixture.LoadCatalog();
        IcPublishedRoute route = catalog.PublishedRoutes.First(row => row.Publication.Axes.WorkflowId == workflow &&
            (row.DynamicPublication is IcReferencePublication { Composite: not null }) == composite);
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);
        IcRuntimePlanAuthority authority = new((IcRuntimePlanKind)kind, source.TreeDigest, route.RouteId);
        IcResolvedInput reference = new("reference-base", "reference-base", 1);
        IcBankReplaceCompileRequest bank = new(new IcRuleCompileRequest([reference], [], []),
            new FirmwareArtifactPayload("reference-base", new byte[1]), reference,
            new TopologySelection(2, "cascade", TopologySelectionSource.Requested, "ic-count"), []);
        IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> result = bankRequest
            ? IcPublishedPlanBinding.Admit(route, route.Publication.Selections[0], catalog, source, authority, bank)
            : IcPublishedPlanBinding.Admit(route, route.Publication.Selections[0], catalog, source, authority, RuntimeRequest(1, 0));
        IcFileError error = Assert.IsType<IcFileResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Failure>(result).Error;
        Assert.Equal(IcFileErrorCode.UnsupportedPlan, error.Code);
        Assert.Equal(workflow, error.Subject);
    }

    /// <summary>A runtime proof cannot supply the accepted-plan exception to an unknown layout.</summary>
    [Fact]
    public void RuntimeBindingCannotAdmitUnknownIntegrity()
    {
        (IcRuleCatalog catalog, IcPublishedRoute route, IcCatalogSelectionDeclaration declaration) = RuntimeCase();
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);
        IcPublishedPlanBinding binding = AssertRuntimeSuccess(
            IcPublishedPlanBinding.Admit(route, declaration, catalog, source,
                new IcRuntimePlanAuthority(IcRuntimePlanKind.Logical, source.TreeDigest, route.RouteId), RuntimeRequest(1, 0),
                RuntimeOutputFacts(declaration))).Value.Binding;
        IcCatalogRouteFacts facts = Assert.IsType<IcCatalogProjection>(IcCatalogProjector.Project(catalog, [route.Publication]).Projection).Routes[0];
        IcCatalogSelectedFacts selected = facts.Selections[0];
        IcLayout unknown = selected.Layout with
        {
            Integrity = [new IcIntegrity("synthetic-unknown", null, "unknown", "No integrity contract.", [], [])],
        };
        facts = facts with { Selections = [selected with { Layout = unknown }] };
        CanonicalCapabilityPolicySnapshot policy = BuiltInCanonicalCapabilityPolicy.Load();
        CanonicalCapabilityPolicyRoute supported = policy.Routes.First(static row => row.Publication.Value == CapabilityPublicationStatus.Supported);
        policy = policy with
        {
            Routes = [supported with { Identity = new CapabilityRouteIdentity(facts.Axes.IcId,
            facts.Axes.WorkflowId, facts.Axes.IcCountVariant, facts.Axes.MapVariant) }]
        };
        IcCatalogPolicyProjectionResult result = IcCatalogPolicyProjection.Join(new IcCatalogProjection([], [facts]), policy, [binding]);
        Assert.True(binding.Matches(route.RouteId, facts.Selections[0]));
        Assert.Equal(IcCatalogIssueCode.UnknownIntegrity, Assert.Single(result.Issues).Code);
        Assert.False(new IcPolicyBoundCatalogRoute(policy.Routes[0].Identity, facts, policy.Routes[0])
        {
            PlanBindings = [binding],
        }.UsesAcceptedPlanIntegrityException);

        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.SelectPublished(
            catalog, route, declaration, [])).Value with
        { Layout = unknown };
        IcBuiltInFirmwareSource host = new(BuiltInIcTreeSource.Instance);
        CanonicalCompiledRoute product = host.ReadCompiledRoute(new CapabilityRouteIdentity(
            "NT51926", ExperienceIds.StandardMerge, "selector-free", "nt51926-standard-merge-256k")).Require();
        IcPhysicalMapCompilationContext context = Assert.IsType<IcPhysicalMapCompilationContext>(product.Composition.V2Details.Provenance.Context);
        BuiltInFirmwareSourceRefusal metadata = Assert.IsType<BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Refused>(
            IcBuiltInFirmwarePublication.CreateStaticMetadata(policy.Routes[0].Identity, selection, route.Profiles[0], context,
                product.Composition.V2Details.InputContract, binding)).Refusal;
        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, metadata.Kind);
        Assert.Equal(Assert.Single(IcMetadataProjector.Project(unknown).Errors), metadata.IcError);
    }

    /// <summary>Route metadata reads the bound map only for a declaration that names its source and that map.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RouteMetadataRefusesADeclarationOutsideTheBoundMap(bool withoutSource)
    {
        (IcRuleCatalog catalog, IcPublishedRoute runtime, IcCatalogSelectionDeclaration declaration) = RuntimeCase();
        IcTreeSourceIdentity source = new(new string('a', 64), 1, 1);
        IcPublishedPlanBinding binding = AssertRuntimeSuccess(
            IcPublishedPlanBinding.Admit(runtime, declaration, catalog, source,
                new IcRuntimePlanAuthority(IcRuntimePlanKind.Logical, source.TreeDigest, runtime.RouteId), RuntimeRequest(1, 0),
                RuntimeOutputFacts(declaration))).Value.Binding;
        CapabilityRouteIdentity identity = new("NT51926", ExperienceIds.StandardMerge, "selector-free", "nt51926-standard-merge-256k");
        IcPublishedRoute route = catalog.PublishedRoutes.Single(candidate => candidate.Publication.Axes.IcId == identity.IcId &&
            candidate.Publication.Axes.WorkflowId == identity.WorkflowId && candidate.Publication.Axes.MapVariant == identity.MapVariant);
        IcRuleSelection selection = Assert.IsType<IcFileResult<IcRuleSelection>.Success>(IcRuleSelector.SelectPublished(
            catalog, route, route.Publication.Selections[0], [])).Value;
        IcBuiltInFirmwareSource host = new(BuiltInIcTreeSource.Instance);
        CanonicalCompiledRoute product = host.ReadCompiledRoute(identity).Require();
        IcPublishedProfile profile = route.Profiles[0] with
        {
            MetadataPlan = [.. route.Profiles[0].MetadataPlan.Select(entry => withoutSource
                ? entry with { Source = null }
                : entry with { MapId = "synthetic-other-map" })],
        };

        BuiltInFirmwareSourceRefusal refusal = Assert.IsType<BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Refused>(
            IcBuiltInFirmwarePublication.CreateStaticMetadata(identity, selection, profile,
                Assert.IsType<IcPhysicalMapCompilationContext>(product.Composition.V2Details.Provenance.Context),
                product.Composition.V2Details.InputContract, binding)).Refusal;

        Assert.Equal(BuiltInFirmwareSourceRefusalKind.MissingFact, refusal.Kind);
        Assert.EndsWith(".MetadataPlan.ExactMapSource", refusal.Fact, StringComparison.Ordinal);
    }
}
