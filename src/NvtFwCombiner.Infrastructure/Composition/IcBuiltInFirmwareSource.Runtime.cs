// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private readonly ImmutableArray<IcCatalogRoutePublication> _runtimePublications;

    public BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings> CreateCatalogBindings()
    {
        BuiltInFirmwareSourceRefusal? refusal = _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? refused.Refusal
            : ValidateDeclaredAssociation();
        return refusal is not null
            ? new BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Refused(refusal)
            : new BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Available(new(
            () => _policy.Value,
            IsRuntimeDynamic,
            identity => ReadCompiledRoute(identity).Require(),
            () => identity => ReadDynamicRoute(identity).Require(),
            (definitions, dynamicDefinitions) => CreateCapabilityDisclosure(definitions, dynamicDefinitions).Require(),
            IReadOnlyList<MetadataPlanDefinition> () => CreateFullImageMetadataPlans().Require(),
            PreloadRuntimeDependencies));
    }

    public BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter> CreateDynamicCompiler()
    {
        return _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? new BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Refused(refused.Refusal)
            : new BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Available(
                new IcDynamicCompilationAdapter(this));
    }

    internal void PreloadRuntimeDependencies(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = _catalog.Value.Require();
        cancellationToken.ThrowIfCancellationRequested();
    }

    internal BuiltInFirmwareSourceResult<CanonicalCompiledRoute> ReadCompiledRoute(CapabilityRouteIdentity identity)
    {
        return ReadStaticProduct(identity);
    }

    internal BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadDynamicRoute(CapabilityRouteIdentity identity)
    {
        return RefuseIncompleteRuntimeProduct<CanonicalDynamicRoute>(identity);
    }

    private BuiltInFirmwareSourceResult<T>.Refused RefuseIncompleteRuntimeProduct<T>(CapabilityRouteIdentity identity)
    {
        BuiltInFirmwareSourceResult<IcCatalogRouteFacts> selected = ReadRuntimeSelections(identity);
        if (selected is BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<T>.Refused(refused.Refusal);
        }
        if (MissingSelectionDiscriminator(identity) is { } discriminator)
        {
            return Missing<T>(discriminator);
        }
        foreach (IcCatalogSelectedFacts facts in selected.Require().Selections)
        {
            IcRuleSelection selection = new(_catalog.Value.Require().Ics[facts.Identity.Document.SourcePath],
                facts.Binding, facts.Layout, facts.Plan, facts.Naming, facts.SelectionFacts);
            IcFileResult<CompiledOutputNamingRequirement> naming = IcContractProjector.ProjectNaming(selection);
            if (naming is IcFileResult<CompiledOutputNamingRequirement>.Failure failure)
            {
                return new BuiltInFirmwareSourceResult<T>.Refused(new(
                    BuiltInFirmwareSourceRefusalKind.ProjectionRejected,
                    $"Routes[{identity.RouteId}].{failure.Error.Subject}", failure.Error));
            }
        }
        return Missing<T>($"Routes[{identity.RouteId}].CompilationContract.IcPolicyFingerprintBinding");
    }

    internal BuiltInFirmwareSourceResult<IcCatalogRouteFacts> ReadRuntimeSelections(CapabilityRouteIdentity identity,
        IReadOnlyList<IcPublishedPlanBinding>? admittedPlans = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Refused(refused.Refusal);
        }
        if (ValidateDeclaredAssociation() is { } associationRefusal)
        {
            return new BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Refused(associationRefusal);
        }
        CanonicalCapabilityPolicyRoute? policyRoute = _policy.Value.Routes.FirstOrDefault(route => route.Identity == identity);
        if (policyRoute is null)
        {
            return Missing<IcCatalogRouteFacts>($"Routes[{identity.RouteId}].CanonicalPublication");
        }
        IcCatalogRouteAxes axes = new(identity.IcId, identity.WorkflowId, identity.IcCountVariant, identity.MapVariant);
        // Only an explicit publication may associate a policy route with IC declarations.
        IEnumerable<IcCatalogRoutePublication> publications = _runtimePublications.IsDefault
            ? _catalog.Value.Require().PublishedRoutes.Where(route => route.RouteId == identity.RouteId)
                .Select(static route => route.Publication)
            : _runtimePublications;
        IcCatalogRoutePublication[] matches = [.. publications.Where(publication => publication.Axes == axes)];
        if (matches.Length == 0)
        {
            matches = [new IcCatalogRoutePublication(axes, [])];
        }
        IcCatalogProjectionResult result = IcCatalogProjector.Project(_catalog.Value.Require(), matches);
        if (result.Projection is not { } projection || !result.Issues.IsEmpty)
        {
            IcCatalogIssue issue = result.Issues[0];
            return RefuseCatalogSelection(identity, issue);
        }
        // The existing join owns policy association and the unknown-integrity gate.
        // A one-row view does not change decisions, ranking, defaults or support.
        IcCatalogPolicyProjectionResult joined = IcCatalogPolicyProjection.Join(projection,
            _policy.Value with { Routes = [policyRoute] }, admittedPlans);
        return !joined.Succeeded
            ? RefuseCatalogSelection(identity, joined.Issues[0])
            : new BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Available(projection.Routes[0]);
    }

    private static BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Refused RefuseCatalogSelection(
        CapabilityRouteIdentity identity, IcCatalogIssue issue)
    {
        return new(new BuiltInFirmwareSourceRefusal(BuiltInFirmwareSourceRefusalKind.SelectionRejected,
            $"Routes[{identity.RouteId}].IcSelections.{issue.Code}", issue.SourceError)
        {
            CatalogIssue = issue,
        });
    }

    private bool IsRuntimeDynamic(CapabilityRouteIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        IcRuleCatalog catalog = _catalog.Value.Require();
        IcPublishedRoute? row = catalog.PublishedRoutes.FirstOrDefault(route => route.RouteId == identity.RouteId &&
            route.Publication.Axes == new IcCatalogRouteAxes(identity.IcId, identity.WorkflowId,
                identity.IcCountVariant, identity.MapVariant));
        if (row is null || !_policy.Value.Routes.Any(route => route.Identity == identity))
        {
            return Missing<bool>($"Routes[{identity.RouteId}].CanonicalPublication").Require();
        }
        if (row.Profiles.Any(static profile => profile.SourceEnvelopeScope is null))
        {
            return Missing<bool>($"Routes[{identity.RouteId}].CompilationContract.SourceEnvelopeScope").Require();
        }
        if (identity.WorkflowId is ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace or ExperienceIds.CtrlRamReplace ||
            row.Publication.Selections.Length != 1 || row.Profiles.Any(static profile => profile.SourceEnvelopeScope == "profile"))
        {
            return true;
        }
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(catalog, identity.IcId,
            declaration.BindingId, declaration.Facts);
        return selected is not IcFileResult<IcRuleSelection>.Success success
            ? Missing<bool>($"Routes[{identity.RouteId}].ExactSelection").Require()
            : success.Value.Contract is { Groups.IsEmpty: false };
    }
}
