// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadDeclaredDynamicRoute(CapabilityRouteIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(refused.Refusal);
        }
        IcPublishedRoute? row = FindDynamicPublication(identity);
        if (row is null || row.Publication.Selections.IsEmpty)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.ExactPublishedRoute");
        }
        // These facts are not in the current publication declaration. A true IC
        // definition cannot borrow V2's family, report or composite bindings.
        if (identity.WorkflowId == ExperienceIds.GeneralMerge)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.DeclaredLogicalFamilyId");
        }
        if (identity.WorkflowId == ExperienceIds.CtrlRamReplace)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.PostbuildReportAndMemoryBindings");
        }
        if (identity.WorkflowId != ExperienceIds.GeneralReplace || row.Profiles is not [IcPublishedProfile profile] ||
            row.Publication.Selections is not [IcCatalogSelectionDeclaration declaration])
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.CompilationContract");
        }
        BuiltInFirmwareSourceResult<IcRuleSelection> selected = SelectDynamicDeclaration(identity, declaration, declaration.Facts);
        if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused selectionRefused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(selectionRefused.Refusal);
        }
        if (!selected.Require().Facts.TryGetValue("ic-count", out IcFactValue? count) || IcRuleSelector.ParseInteger(count) != 1)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.GeneralReplace.DeclaredSingleTopology");
        }
        BuiltInIcTreeCapture capture = _capture.Value.Capture ?? throw new InvalidOperationException("An admitted catalog requires its capture.");
        IcFileResult<IcCompilationIdentity> projected = IcContractProjector.ProjectIdentity(selected.Require(), identity.IcId,
            capture.ReceiptSha256, capture.Identity, capture.FileHashes, capture.UnitHashes);
        if (projected is IcFileResult<IcCompilationIdentity>.Failure failure)
        {
            return DynamicFailure<CanonicalDynamicRoute>(failure.Error);
        }
        IcCompilationIdentity sourceIdentity = ((IcFileResult<IcCompilationIdentity>.Success)projected).Value;
        CanonicalCapabilityCompilationContract contract = new(profile.ProfileId, profile.ProfileVersion, sourceIdentity.UnitH3,
            [identity.MapVariant], CapabilityDefinitionFingerprint.RuntimeReferenceReplaceCompilerSemanticId);
        string fingerprint = CapabilityDefinitionFingerprint.Compute(identity, contract.ProfileId, contract.ProfileVersion,
            contract.TrustedDefinitionSha256, contract.AllowedMapVariantIds, contract.CompilerSemanticId, contract.SemanticBindingIds);
        return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Available(new CanonicalDynamicRoute(fingerprint, contract,
            new CapabilityNumberChoice(IcNumberSelectionTokens.SingleChip, "1 IC")));
    }

    private IcPublishedRoute? FindDynamicPublication(CapabilityRouteIdentity identity)
    {
        return _catalog.Value.Require().PublishedRoutes.FirstOrDefault(route => route.RouteId == identity.RouteId &&
            route.Publication.Axes == new IcCatalogRouteAxes(identity.IcId, identity.WorkflowId, identity.IcCountVariant, identity.MapVariant));
    }

    private ImmutableArray<(string MapId, IcLayout Layout)> ReadDynamicLayouts(string icId, string workflowId)
    {
        IcRuleCatalog catalog = _catalog.Value.Require();
        List<(string MapId, IcLayout Layout)> layouts = [];
        foreach (IcPublishedRoute row in catalog.PublishedRoutes.Where(route =>
            route.Publication.Axes.IcId == icId && route.Publication.Axes.WorkflowId == workflowId))
        {
            foreach (IcCatalogSelectionDeclaration declaration in row.Publication.Selections)
            {
                IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(catalog, icId, declaration.BindingId, declaration.Facts);
                if (selected is IcFileResult<IcRuleSelection>.Success success)
                {
                    layouts.Add((row.Publication.Axes.MapVariant, success.Value.Layout));
                }
            }
        }
        return [.. layouts];
    }
}
