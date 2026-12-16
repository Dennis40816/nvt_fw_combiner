// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareRouteCompilation
{
    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileBankReplace(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, IcBankReplaceCompileRequest request,
        CompiledComposition? declaredLayout = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(request);
        BuiltInFirmwareSourceResult<IcRuleSelection> selected = SelectDynamicDeclaration(identity, declaration, declaration.Facts, out (IcPublishedRoute Route, IcCatalogSelectionDeclaration Declaration) published);
        if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
        }
        IcRuleSelection selection = selected.Require();
        BuiltInFirmwareSourceResult<IcBankReplaceCompileRequest> resolved = ResolveBankFirmwareVersionMaps(identity, selection, request, null);
        return resolved is BuiltInFirmwareSourceResult<IcBankReplaceCompileRequest>.Refused versionRefused
            ? new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(versionRefused.Refusal)
            : CompileSelectedBanks(identity, published.Route, published.Declaration, selection, resolved.Require(), declaredLayout, null);
    }

    private BuiltInFirmwareSourceResult<CompiledComposition> CompileSelectedBanks(
        CapabilityRouteIdentity identity, IcPublishedRoute row, IcCatalogSelectionDeclaration declaration, IcRuleSelection selection,
        IcBankReplaceCompileRequest request, CompiledComposition? declaredLayout, ImmutableDictionary<string, IcFactValue>? runtimeFacts)
    {
        if (row.DynamicPublication is not { CompositeProfileId: { Length: > 0 } profileId, CompositeProfileVersion: { Length: > 0 } profileVersion })
        {
            return _source.Missing<CompiledComposition>("Dynamic.Publication.CompositeProfile");
        }
        BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)> result =
            CompilePublishedPlan(identity, row, declaration, request, runtimeFacts?.Except(declaration.Facts).ToImmutableDictionary());
        if (result is BuiltInFirmwareSourceResult<(IcCompiledRulePlan Plan, IcPublishedPlanBinding Binding)>.Refused planRefused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(planRefused.Refusal);
        }
        IcCompiledRulePlan compiled = result.Require().Plan;
        IcPublishedRoute[] layouts = _source.Publication.FindDynamicBankLayouts(identity, row);
        if (layouts is not [IcPublishedRoute layoutRow])
        {
            return _source.Missing<CompiledComposition>("Dynamic.ReferenceBanks.DeclaredLayoutAssociation");
        }
        if (declaredLayout is null)
        {
            BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute> layoutResult = _source.ReadAbCtrlRamRoute(identity, request.Reference, canonicalLayoutTopology: true);
            if (layoutResult is BuiltInFirmwareSourceResult<BuiltInAbCtrlRamRoute>.Refused layoutRefused)
            {
                return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(layoutRefused.Refusal);
            }
            declaredLayout = layoutResult.Require().Layout;
        }
        if (declaredLayout.V2Details.Provenance.Context is not IcPhysicalMapCompilationContext layoutContext ||
            declaredLayout.V2Details.ProfileId != layoutRow.Profiles[0].ProfileId ||
            declaredLayout.V2Details.ProfileVersion != layoutRow.Profiles[0].ProfileVersion || layoutContext.MapId != identity.MapVariant)
        {
            return _source.Missing<CompiledComposition>("Dynamic.ReferenceBanks.ExactIcLayout");
        }
        List<CompiledReferenceBank> banks = [];
        foreach ((BankReferencePlanBinding binding, IcCompiledBankLocal local) in compiled.BankLocals)
        {
            BuiltInFirmwareSourceResult<CompiledComposition> localResult = MaterializeDynamicBankLocal(identity, request, binding.Reference, local);
            if (localResult is BuiltInFirmwareSourceResult<CompiledComposition>.Refused localRefused)
            {
                return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(localRefused.Refusal);
            }
            banks.Add(new CompiledReferenceBank(binding.BankInstanceId, binding.WorkspaceId,
                binding.OutputRange, binding.Reference.Identity, localResult.Require()));
        }
        BuiltInIcTreeCapture capture = _source.Capture.Capture ?? throw new InvalidOperationException("An admitted catalog requires its capture.");
        IcFileResult<IcCompilationIdentity> projected = IcContractProjector.ProjectIdentity(selection, identity.IcId,
            capture.ReceiptSha256, capture.Identity, capture.FileHashes, capture.UnitHashes);
        return projected is IcFileResult<IcCompilationIdentity>.Failure identityFailure
            ? DynamicFailure<CompiledComposition>(identityFailure.Error)
            : DynamicCompositionResult(IcContractProjector.ProjectReferenceBankComposition(selection, compiled,
                ((IcFileResult<IcCompilationIdentity>.Success)projected).Value, layoutRow.Profiles[0], declaredLayout,
                request.Reference, [.. banks], profileId, profileVersion));
    }

    private BuiltInFirmwareSourceResult<CompiledComposition> MaterializeDynamicBankLocal(CapabilityRouteIdentity identity,
        IcBankReplaceCompileRequest request, FirmwareArtifactPayload slice, IcCompiledBankLocal bank)
    {
        IcRuleCatalog catalog = _source.Catalog.Require();
        // A bank-local compilation takes its topology from the selected chip count, not from the caller's outer selection.
        TopologySelection topology = IcNumberSelectionTokens.NumberSelectorTopology(request.Topology.ChipCount);
        IcRuleSelection local = bank.Selection;
        IcPublishedRoute[] parents = _source.Publication.FindDynamicBankLocals(identity, local);
        if (parents is not [IcPublishedRoute parent])
        {
            return _source.Missing<CompiledComposition>("Dynamic.ReferenceBanks.DeclaredLocalAssociation");
        }
        CapabilityRouteIdentity localIdentity = new(identity.IcId, ExperienceIds.CtrlRamReplace,
            parent.Publication.Axes.IcCountVariant, parent.Publication.Axes.MapVariant);
        BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> factsResult = bank.Request.FirmwareVersionMap is { } versionMap
            ? new BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Available(versionMap)
            : ReadDynamicPhysicalFacts(localIdentity, local, [new FirmwareArtifactPayload(request.ReferenceBinding.BindingId, slice.Bytes)], topology);
        if (factsResult is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused factsRefused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(factsRefused.Refusal);
        }
        BuiltInIcTreeCapture capture = _source.Capture.Capture ?? throw new InvalidOperationException("An admitted catalog requires its capture.");
        IcFileResult<IcCompilationIdentity> projected = IcContractProjector.ProjectIdentity(local, identity.IcId,
            capture.ReceiptSha256, capture.Identity, capture.FileHashes, capture.UnitHashes);
        return projected is IcFileResult<IcCompilationIdentity>.Failure identityFailure
            ? DynamicFailure<CompiledComposition>(identityFailure.Error)
            : DynamicCompositionResult(IcContractProjector.ProjectDynamicComposition(catalog, local,
                bank.Compiled, ((IcFileResult<IcCompilationIdentity>.Success)projected).Value,
                parent.Profiles[0], parent.Publication.Axes.MapVariant, bank.Request.Inputs, topology,
                [new FirmwareArtifactIdentity(request.ReferenceBinding.BindingId, slice.Identity.Sha256, slice.LengthBytes)], factsResult.Require()));
    }

    private static BuiltInFirmwareSourceResult<T> DynamicCompositionResult<T>(IcFileResult<T> result)
    {
        return result switch
        {
            IcFileResult<T>.Success success => new BuiltInFirmwareSourceResult<T>.Available(success.Value),
            IcFileResult<T>.Failure failure => DynamicFailure<T>(failure.Error),
            _ => throw new InvalidOperationException("Unknown IC composition projection result."),
        };
    }
}
