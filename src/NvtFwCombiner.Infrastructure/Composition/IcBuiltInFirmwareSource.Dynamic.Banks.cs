// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    internal BuiltInFirmwareSourceResult<CompiledComposition> CompileBankReplace(
        CapabilityRouteIdentity identity, IcCatalogSelectionDeclaration declaration, IcBankReplaceCompileRequest request,
        CompiledComposition? declaredLayout = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(declaration);
        ArgumentNullException.ThrowIfNull(request);
        BuiltInFirmwareSourceResult<IcRuleSelection> selected = SelectDynamicDeclaration(identity, declaration, declaration.Facts);
        if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(refused.Refusal);
        }
        IcRuleSelection selection = selected.Require();
        IcRuleCatalog catalog = _catalog.Value.Require();
        IcPublishedRoute row = catalog.PublishedRoutes.First(route => route.RouteId == identity.RouteId);
        declaration = row.Publication.Selections.First(candidate => SameDynamicDeclaration(candidate, declaration));
        IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(catalog, selection, request);
        if (result is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return DynamicFailure<CompiledComposition>(failure.Error);
        }
        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)result).Value;
        IcPublishedPlanAdmission admission = IcPublishedPlanBinding.Admit(row, declaration, compiled.Plan, selection.Facts, catalog);
        if (admission.Binding is null)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(new(
                BuiltInFirmwareSourceRefusalKind.CompilationRejected, "Dynamic.CanonicalPlanBinding")
            {
                PlanBindingRefusal = admission.Refusal,
            });
        }
        IcPublishedRoute[] layouts = [.. catalog.PublishedRoutes.Where(candidate => candidate.Publication.Axes.IcId == identity.IcId &&
            candidate.Publication.Axes.WorkflowId == ExperienceIds.AbMerge && candidate.Publication.Axes.MapVariant == identity.MapVariant &&
            candidate.Profiles.Length == 1 && row.Profiles.Any(profile => profile.ProfileId == candidate.Profiles[0].ProfileId &&
                profile.ProfileVersion == candidate.Profiles[0].ProfileVersion))];
        if (layouts is not [IcPublishedRoute layoutRow])
        {
            return Missing<CompiledComposition>("Dynamic.ReferenceBanks.DeclaredLayoutAssociation");
        }
        if (declaredLayout is null)
        {
            CapabilityRouteIdentity layoutIdentity = new(identity.IcId, ExperienceIds.AbMerge,
                layoutRow.Publication.Axes.IcCountVariant, layoutRow.Publication.Axes.MapVariant);
            BuiltInFirmwareSourceResult<CanonicalCompiledRoute> layoutResult = ReadCompiledRoute(layoutIdentity);
            if (layoutResult is BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused layoutRefused)
            {
                return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(layoutRefused.Refusal);
            }
            declaredLayout = layoutResult.Require().Composition;
        }
        if (declaredLayout.V2Details.Provenance.Context is not IcPhysicalMapCompilationContext layoutContext ||
            declaredLayout.V2Details.ProfileId != layoutRow.Profiles[0].ProfileId ||
            declaredLayout.V2Details.ProfileVersion != layoutRow.Profiles[0].ProfileVersion || layoutContext.MapId != identity.MapVariant)
        {
            return Missing<CompiledComposition>("Dynamic.ReferenceBanks.ExactIcLayout");
        }
        List<CompiledReferenceBank> banks = [];
        foreach (IcBankReplaceRequest bank in request.Banks.OrderBy(static bank => bank.BankInstanceId, StringComparer.Ordinal))
        {
            BuiltInFirmwareSourceResult<CompiledComposition> localResult = MaterializeDynamicBankLocal(identity, selection, compiled, request, bank);
            if (localResult is BuiltInFirmwareSourceResult<CompiledComposition>.Refused localRefused)
            {
                return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(localRefused.Refusal);
            }
            FirmwareArtifactPayload slice = compiled.CapturedReferences.First(artifact => artifact.ArtifactId ==
                "ab-replace/" + bank.BankInstanceId + "/reference");
            IcRegion region = selection.Layout.Regions[bank.BankInstanceId];
            banks.Add(new CompiledReferenceBank(bank.BankInstanceId, "ab-replace/" + bank.BankInstanceId + "/work",
                new ByteRange(region.Range.Start, slice.LengthBytes), slice.Identity, localResult.Require()));
        }
        BuiltInIcTreeCapture capture = _capture.Value.Capture ?? throw new InvalidOperationException("An admitted catalog requires its capture.");
        IcFileResult<IcCompilationIdentity> projected = IcContractProjector.ProjectIdentity(selection, identity.IcId,
            capture.ReceiptSha256, capture.Identity, capture.FileHashes, capture.UnitHashes);
        return projected is IcFileResult<IcCompilationIdentity>.Failure identityFailure
            ? DynamicFailure<CompiledComposition>(identityFailure.Error)
            : DynamicCompositionResult(IcContractProjector.ProjectReferenceBankComposition(selection, compiled,
                ((IcFileResult<IcCompilationIdentity>.Success)projected).Value, layoutRow.Profiles[0], declaredLayout, request.Reference, [.. banks]));
    }

    private BuiltInFirmwareSourceResult<CompiledComposition> MaterializeDynamicBankLocal(CapabilityRouteIdentity identity,
        IcRuleSelection outer, IcCompiledRulePlan outerCompiled, IcBankReplaceCompileRequest request, IcBankReplaceRequest bank)
    {
        IcRuleCatalog catalog = _catalog.Value.Require();
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(catalog, outer, bank.BankInstanceId, request.Topology);
        IcPublishedRoute[] parents = [.. catalog.PublishedRoutes.Where(candidate => candidate.Publication.Axes.IcId == identity.IcId &&
            candidate.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace && candidate.Profiles.Length == 1 &&
            candidate.Publication.Selections.Any(declaration => declaration.SourcePath == local.Ic.SourcePath &&
                declaration.BindingId == local.Binding.Id && declaration.LayoutId == local.Layout.Id && declaration.PlanId == local.Plan.Id))];
        if (parents is not [IcPublishedRoute parent])
        {
            return Missing<CompiledComposition>("Dynamic.ReferenceBanks.DeclaredLocalAssociation");
        }
        FirmwareArtifactPayload slice = outerCompiled.CapturedReferences.First(artifact => artifact.ArtifactId ==
            "ab-replace/" + bank.BankInstanceId + "/reference");
        IcStep[] stages = [.. local.Plan.Pre, .. local.Plan.Steps, .. local.Plan.Post];
        IcStep[] active = [.. stages.Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, local.Facts, step.Mark))];
        if (active is not [IcStep { Run: { } run }])
        {
            return Missing<CompiledComposition>("Dynamic.ReferenceBanks.LocalProcessor");
        }
        IcRuleCompileRequest localRequest = new([request.ReferenceBinding with { Length = slice.LengthBytes }, .. bank.TpSources],
            bank.Mappings, ImmutableDictionary<string, IcResolvedProcessor>.Empty.Add(run, bank.Processor));
        // Reuse the same local compiler and request as the checked outer bank
        // compilation; this is materialization, not a second planner/model.
        IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(catalog, local, localRequest);
        if (result is IcFileResult<IcCompiledRulePlan>.Failure failure)
        {
            return DynamicFailure<CompiledComposition>(failure.Error);
        }
        CapabilityRouteIdentity localIdentity = new(identity.IcId, ExperienceIds.CtrlRamReplace,
            parent.Publication.Axes.IcCountVariant, parent.Publication.Axes.MapVariant);
        BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap> factsResult = ReadDynamicPhysicalFacts(
            localIdentity, local, [new FirmwareArtifactPayload(request.ReferenceBinding.BindingId, slice.Bytes)], request.Topology);
        if (factsResult is BuiltInFirmwareSourceResult<FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap>.Refused factsRefused)
        {
            return new BuiltInFirmwareSourceResult<CompiledComposition>.Refused(factsRefused.Refusal);
        }
        BuiltInIcTreeCapture capture = _capture.Value.Capture ?? throw new InvalidOperationException("An admitted catalog requires its capture.");
        IcFileResult<IcCompilationIdentity> projected = IcContractProjector.ProjectIdentity(local, identity.IcId,
            capture.ReceiptSha256, capture.Identity, capture.FileHashes, capture.UnitHashes);
        return projected is IcFileResult<IcCompilationIdentity>.Failure identityFailure
            ? DynamicFailure<CompiledComposition>(identityFailure.Error)
            : DynamicCompositionResult(IcContractProjector.ProjectDynamicComposition(catalog, local,
                ((IcFileResult<IcCompiledRulePlan>.Success)result).Value, ((IcFileResult<IcCompilationIdentity>.Success)projected).Value,
                parent.Profiles[0], parent.Publication.Axes.MapVariant, localRequest.Inputs, request.Topology,
                [new FirmwareArtifactIdentity(request.ReferenceBinding.BindingId, slice.Identity.Sha256, slice.LengthBytes)], factsResult.Require()));
    }

    private static BuiltInFirmwareSourceResult<CompiledComposition> DynamicCompositionResult(IcFileResult<CompiledComposition> result)
    {
        return result switch
        {
            IcFileResult<CompiledComposition>.Success success => new BuiltInFirmwareSourceResult<CompiledComposition>.Available(success.Value),
            IcFileResult<CompiledComposition>.Failure failure => DynamicFailure<CompiledComposition>(failure.Error),
            _ => throw new InvalidOperationException("Unknown IC composition projection result."),
        };
    }
}
