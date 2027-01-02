// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwarePublication
{
    /// <summary>Projects the declared logical-output capability.</summary>
    internal BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadLogicalDynamicPublication(
        CapabilityRouteIdentity identity, (IcPublishedRoute Route, IcCatalogRouteFacts Facts) published)
    {
        (IcPublishedRoute row, IcCatalogRouteFacts facts) = published;
        if (row.DynamicPublication is not IcLogicalPublication { FamilyId: { Length: > 0 } family })
        {
            return IcBuiltInFirmwareRouteCompilation.DynamicFailure<CanonicalDynamicRoute>(CapabilityCatalogIssueCodes.LogicalFamilyBindingMissing);
        }
        if (identity.IcCountVariant != "not-applicable" || identity.MapVariant != "generic" ||
            row.Profiles is not [IcPublishedProfile profile] || facts.Selections is not [IcCatalogSelectedFacts selected])
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.LogicalAxesAndProfile");
        }
        BuiltInFirmwareSourceResult<IcCompilationIdentity> source = ProjectDynamicPublicationIdentity(identity, selected.Selection);
        return source is BuiltInFirmwareSourceResult<IcCompilationIdentity>.Refused sourceRefused
            ? new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(sourceRefused.Refusal)
            : PublishDynamicContract(identity, new CanonicalCapabilityCompilationContract(profile.ProfileId, profile.ProfileVersion,
                source.Require().Receipt.UnitH3, ["generic"],
                CapabilityDefinitionFingerprint.LogicalOutputCompilerSemanticId,
                ["family:" + family], allowsLogicalOutput: true, declaredLogicalFamilyId: family));
    }

    /// <summary>Projects identity from the captured IC tree without runtime authority.</summary>
    internal BuiltInFirmwareSourceResult<IcCompilationIdentity> ProjectDynamicPublicationIdentity(
        CapabilityRouteIdentity identity, IcRuleSelection selection)
    {
        BuiltInIcTreeCapture capture = _capture;
        return IcContractProjector.ProjectIdentity(selection, identity.IcId, capture.ReceiptSha256,
            capture.Identity, capture.FileHashes, capture.UnitHashes) switch
        {
            IcFileResult<IcCompilationIdentity>.Success success =>
                new BuiltInFirmwareSourceResult<IcCompilationIdentity>.Available(success.Value),
            IcFileResult<IcCompilationIdentity>.Failure failure => IcBuiltInFirmwareRouteCompilation.DynamicFailure<IcCompilationIdentity>(failure.Error),
            _ => throw new InvalidOperationException("Unknown IC identity projection result."),
        };
    }

    /// <summary>Reads declared layouts in catalog and selection order.</summary>
    internal ImmutableArray<(string MapId, IcLayout Layout)> ReadDynamicLayouts(string icId, string workflowId)
    {
        IcRuleCatalog catalog = _catalog;
        List<(string MapId, IcLayout Layout)> layouts = [];
        foreach (IcPublishedRoute row in catalog.PublishedRoutes.Where(route =>
            route.Publication.Axes.IcId == icId && route.Publication.Axes.WorkflowId == workflowId))
        {
            CapabilityRouteIdentity identity = new(icId, workflowId, row.Publication.Axes.IcCountVariant, row.Publication.Axes.MapVariant);
            foreach (IcCatalogSelectedFacts facts in catalog.FindPublishedRoute(row.RouteId)!.Value.Facts.Selections)
            {
                layouts.Add((IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(identity, facts.Selection), facts.Layout));
            }
        }
        return [.. layouts];
    }

    /// <summary>Publishes the declared contract with its exact tree and policy association.</summary>
    internal BuiltInFirmwareSourceResult<CanonicalDynamicRoute> PublishDynamicContract(CapabilityRouteIdentity identity,
        CanonicalCapabilityCompilationContract contract, MemoryLayoutContextMap? memory = null,
        CapabilityTopologyChoice? topology = null)
    {
        IcTreeSourceIdentity tree = _capture.Identity;
        contract = contract with { IcSourceTree = tree };
        if (identity.WorkflowId == ExperienceIds.CtrlRamReplace)
        {
            contract = contract.WithRuntimeSourceTree(tree);
        }
        CanonicalCapabilityPolicyRoute? policy = FindPolicy(identity);
        // The catalog owner compares this source identity with the reviewed policy pin.
        return policy is null ? Missing<CanonicalDynamicRoute>("Dynamic.Publication.PolicyPin")
            : new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Available(new(
                CapabilityDefinitionFingerprint.Compute(identity, contract.ProfileId, contract.ProfileVersion,
                    contract.TrustedDefinitionSha256, contract.AllowedMapVariantIds, contract.CompilerSemanticId,
                    contract.SemanticBindingIds), contract, topology,
                MemoryLayoutContext: memory));
    }
}
