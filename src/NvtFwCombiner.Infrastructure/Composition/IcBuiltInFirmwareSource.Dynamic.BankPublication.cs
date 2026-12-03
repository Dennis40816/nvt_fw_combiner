// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadBankDynamicPublication(
        CapabilityRouteIdentity identity, IcPublishedRoute row, IcDynamicRoutePublication publication)
    {
        if (publication.CompositeProfileId is not { Length: > 0 } profileId ||
            publication.CompositeProfileVersion is not { Length: > 0 } profileVersion || !publication.ReportMetadataRoutes.IsEmpty)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.CompositeProfileAndCounterparts");
        }
        BuiltInFirmwareSourceResult<IcRuleSelection> selected = _compilation.SelectDynamicDeclaration(identity,
            row.Publication.Selections[0], row.Publication.Selections[0].Facts);
        if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(refused.Refusal);
        }
        IcRuleSelection outer = selected.Require();
        IcPublishedRoute[] layouts = FindDynamicBankLayouts(identity, row);
        if (layouts is not [IcPublishedRoute layoutRow] ||
            FindDynamicBankLayoutDeclarations(identity, layoutRow) is not [IcCatalogSelectionDeclaration layoutDeclaration] ||
            !outer.Facts.TryGetValue("ic-count", out IcFactValue? count))
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.DeclaredBankLayout");
        }
        try
        {
            TopologySelection topology = new(checked((int)IcRuleSelector.ParseInteger(count)), count.Text,
                TopologySelectionSource.Requested, "ic-count");
            IcRuleSelection local = IcRuleCompiler.SelectBankLocal(_catalog.Value.Require(), outer, "a-bank", topology);
            IcPublishedRoute[] locals = FindDynamicBankLocals(identity, local);
            if (locals is not [IcPublishedRoute localRow] || localRow.Profiles is not [IcPublishedProfile localProfile] || localProfile.IcNumberInputMode is null ||
                local.Layout.Size.Length is not { } capacity)
            {
                return Missing<CanonicalDynamicRoute>("Dynamic.Publication.DeclaredBankLocal");
            }
            BuiltInFirmwareSourceResult<IcRuleSelection> layoutResult = _compilation.SelectDynamicDeclaration(
                new CapabilityRouteIdentity(identity.IcId, ExperienceIds.AbMerge, layoutRow.Publication.Axes.IcCountVariant,
                    layoutRow.Publication.Axes.MapVariant), layoutDeclaration, layoutDeclaration.Facts);
            if (layoutResult is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused layoutRefused)
            {
                return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(layoutRefused.Refusal);
            }
            IcRuleSelection layout = layoutResult.Require();
            IcCompilationIdentity sourceIdentity = ProjectDynamicPublicationIdentity(identity, outer).Require();
            IcCompilationIdentity layoutIdentity = ProjectDynamicPublicationIdentity(identity, layout).Require();
            IcCompilationIdentity localIdentity = ProjectDynamicPublicationIdentity(identity, local).Require();
            IcPhysicalMapCompilationContext layoutContext = RequirePublicationContext(layout, layoutIdentity, identity.MapVariant);
            IcPhysicalMapCompilationContext localContext = RequirePublicationContext(local, localIdentity, localRow.Publication.Axes.MapVariant);
            BankReferenceFinalizationKind finalization = outer.Layout.BankProcessing.Any(static bank =>
                bank.AddressRebases.Any(static rebase => !rebase.Restore))
                ? BankReferenceFinalizationKind.RunAbHeaderProcessor : BankReferenceFinalizationKind.RestoreAddresses;
            string hash = IcContractProjector.ProjectBankDefinitionFingerprint(sourceIdentity, layoutRow.Profiles[0], layoutContext,
                localProfile, localContext, new ByteRange(0, capacity), finalization);
            BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan> postbuild = ReadDynamicPostbuild(local, identity.IcId);
            if (postbuild is BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan>.Refused postbuildRefused)
            {
                return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(postbuildRefused.Refusal);
            }
            LegacyCombinerPostbuildCommandPlan plan = postbuild.Require();
            List<string> bindings = ["bank-definition:" + hash, "postbuild-selector:" + plan.Selector.Token,
                "postbuild-plan:" + LegacyCombinerPostbuildPlanCompiler.CalculateIntegrityFingerprint(plan, capacity)];
            BuiltInFirmwareSourceResult<MemoryLayoutContextMap?> memory = ReadDynamicCounterparts(identity, publication, bindings);
            return memory is BuiltInFirmwareSourceResult<MemoryLayoutContextMap?>.Refused memoryRefused
                ? new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(memoryRefused.Refusal)
                : PublishDynamicContract(identity, new CanonicalCapabilityCompilationContract(profileId, profileVersion, hash,
                    [identity.MapVariant], CapabilityDefinitionFingerprint.RuntimeBankReplaceCompilerSemanticId, bindings), memory: memory.Require());
        }
        catch (IcBindingException exception)
        {
            return IcBuiltInFirmwareRouteCompilation.DynamicFailure<CanonicalDynamicRoute>(exception.Error);
        }
        catch (ArgumentException)
        {
            return IcBuiltInFirmwareRouteCompilation.DynamicFailure<CanonicalDynamicRoute>("Dynamic.Publication.BankDefinitionInvalid");
        }
        catch (OverflowException)
        {
            return IcBuiltInFirmwareRouteCompilation.DynamicFailure<CanonicalDynamicRoute>("Dynamic.Publication.BankDefinitionOverflow");
        }
    }

    private static IcPhysicalMapCompilationContext RequirePublicationContext(IcRuleSelection selection,
        IcCompilationIdentity identity, string mapId)
    {
        return IcContractProjector.ProjectPhysicalContext(selection, identity, mapId) switch
        {
            IcFileResult<IcPhysicalMapCompilationContext>.Success success => success.Value,
            IcFileResult<IcPhysicalMapCompilationContext>.Failure failure => throw new IcBindingException(failure.Error),
            _ => throw new InvalidOperationException("Unknown IC physical context projection result."),
        };
    }

    internal IcPublishedRoute[] FindDynamicBankLayouts(CapabilityRouteIdentity identity, IcPublishedRoute row)
    {
        return [.. _catalog.Value.Require().PublishedRoutes.Where(candidate => candidate.Publication.Axes.IcId == identity.IcId &&
            candidate.Publication.Axes.WorkflowId == ExperienceIds.AbMerge &&
            candidate.Profiles.Length == 1 && row.Profiles.Any(profile => profile.ProfileId == candidate.Profiles[0].ProfileId &&
                profile.ProfileVersion == candidate.Profiles[0].ProfileVersion) &&
            FindDynamicBankLayoutDeclarations(identity, candidate).Length != 0)];
    }

    internal IcCatalogSelectionDeclaration[] FindDynamicBankLayoutDeclarations(CapabilityRouteIdentity identity, IcPublishedRoute row)
    {
        CapabilityRouteIdentity layoutIdentity = new(identity.IcId, ExperienceIds.AbMerge,
            row.Publication.Axes.IcCountVariant, row.Publication.Axes.MapVariant);
        return [.. row.Publication.Selections.Where(declaration =>
        {
            BuiltInFirmwareSourceResult<IcRuleSelection> result = _compilation.SelectDynamicDeclaration(layoutIdentity, declaration, declaration.Facts);
            return result is BuiltInFirmwareSourceResult<IcRuleSelection>.Available selected &&
                IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(layoutIdentity, selected.Value) == identity.MapVariant &&
                MatchesDeclaredCommonAbFormat(selected.Value, identity.MapVariant) &&
                IcContractProjector.MatchesMapInputSelection(selected.Value, null, out _);
        })];
    }

    internal static bool MatchesDeclaredCommonAbFormat(IcRuleSelection selection, string mapId)
    {
        IcMetadataProjection metadata = IcMetadataProjector.Project(selection.Layout);
        FirmwareAbFormatPolicy[] policies = [.. metadata.FormatPolicies];
        return policies.Length == 0 || (policies is [FirmwareAbFormatPolicy policy] &&
            policy.Variants.Any(variant => variant.MapId == mapId && variant.FormatId == policy.CommonFormatId) &&
            selection.Facts.TryGetValue("fields." + policy.ScopeId, out IcFactValue? format) && format.Text == policy.CommonFormatId);
    }

    internal IcPublishedRoute[] FindDynamicBankLocals(CapabilityRouteIdentity identity, IcRuleSelection local)
    {
        IcPublishedRoute[] exact = [.. _catalog.Value.Require().PublishedRoutes.Where(candidate => candidate.Publication.Axes.IcId == identity.IcId &&
            candidate.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace && candidate.Profiles.Length == 1 &&
            candidate.Publication.Selections.Any(declaration => declaration.SourcePath == local.Ic.SourcePath &&
                declaration.BindingId == local.Binding.Id && declaration.LayoutId == local.Layout.Id && declaration.PlanId == local.Plan.Id))];
        return exact.Length != 0 ? exact : [.. _catalog.Value.Require().PublishedRoutes.Where(candidate =>
            candidate.Publication.Axes.IcId == identity.IcId && candidate.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
            candidate.Profiles.Length == 1 && candidate.Publication.Selections.Any(declaration => MatchesCountSelectedBankLocal(candidate, declaration, local)))];
    }
}
