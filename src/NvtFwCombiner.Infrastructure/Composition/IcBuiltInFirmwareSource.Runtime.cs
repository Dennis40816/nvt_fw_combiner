// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Infrastructure.Capabilities;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    public BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings> CreateCatalogBindings()
    {
        BuiltInFirmwareSourceRefusal? refusal = _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? refused.Refusal
            : Publication.ValidateDeclaredAssociation();
        return refusal is not null
            ? new BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Refused(refusal)
            : new BuiltInFirmwareSourceResult<BuiltInFirmwareCatalogBindings>.Available(AssembleCatalogBindings());
    }

    private BuiltInFirmwareCatalogBindings AssembleCatalogBindings()
    {
        return new(
            () => _policy.Value,
            Compilation.IsRuntimeDynamic,
            identity => ReadCompiledRoute(identity).Require(),
            () => identity => ReadDynamicRoute(identity).Require(),
            (definitions, dynamicDefinitions) => CreateCapabilityDisclosure(definitions, dynamicDefinitions).Require(),
            IReadOnlyList<MetadataPlanDefinition> () => CreateFullImageMetadataPlans().Require(),
            PreloadRuntimeDependencies);
    }

    public BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter> CreateDynamicCompiler()
    {
        BuiltInFirmwareSourceRefusal? refusal = _catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused
            ? refused.Refusal : Publication.ValidateDeclaredAssociation();
        return refusal is not null
            ? new BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Refused(refusal)
            : new BuiltInFirmwareSourceResult<ICanonicalDynamicCompilationAdapter>.Available(Compilation.CreateAdapter());
    }

    internal void PreloadRuntimeDependencies(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = CreateCatalogBindings().Require();
        cancellationToken.ThrowIfCancellationRequested();
    }

    internal BuiltInFirmwareSourceResult<IcCatalogRouteFacts> ReadRuntimeSelections(CapabilityRouteIdentity identity,
        IReadOnlyList<IcPublishedPlanBinding>? admittedPlans = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Refused(refused.Refusal);
        }
        if (Publication.ValidateDeclaredAssociation() is { } associationRefusal)
        {
            return new BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Refused(associationRefusal);
        }
        return Publication.FindPolicy(identity) is { } policy
            ? JoinRuntimeSelections(policy, Publication.FindDynamicPublication(identity)?.Facts, admittedPlans)
            : Missing<IcCatalogRouteFacts>($"Routes[{identity.RouteId}].CanonicalPublication");
    }

    private BuiltInFirmwareSourceResult<IcCatalogRouteFacts> JoinRuntimeSelections(
        CanonicalCapabilityPolicyRoute policyRoute, IcCatalogRouteFacts? facts, IReadOnlyList<IcPublishedPlanBinding>? admittedPlans)
    {
        CapabilityRouteIdentity identity = policyRoute.Identity;
        if (!Publication.RuntimePublications.IsDefault)
        {
            // Explicit diagnostic declarations are independent of the captured publication.
            IcCatalogRouteAxes axes = new(identity.IcId, identity.WorkflowId, identity.IcCountVariant, identity.MapVariant);
            IcCatalogProjectionResult result = IcCatalogProjector.Project(_catalog.Value.Require(),
                Publication.RuntimePublications.Where(row => row.Axes == axes));
            if (result.Projection is not { } diagnostic)
            {
                return RefuseCatalogSelection(identity, result.Issues[0]);
            }
            facts = diagnostic.Routes.FirstOrDefault();
        }
        if (facts is null)
        {
            return RefuseCatalogSelection(identity, new IcCatalogIssue(IcCatalogIssueCode.MissingSelection,
                new IcCatalogRouteAxes(identity.IcId, identity.WorkflowId, identity.IcCountVariant, identity.MapVariant)));
        }
        // The existing join owns policy association and the unknown-integrity gate.
        // A one-row view does not change decisions, ranking, defaults or support.
        IcCatalogPolicyProjectionResult joined = IcCatalogPolicyProjection.Join(new IcCatalogProjection([], [facts]),
            _policy.Value with { Routes = [policyRoute] }, admittedPlans);
        return !joined.Succeeded
            ? RefuseCatalogSelection(identity, joined.Issues[0])
            : new BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Available(facts);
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
}
