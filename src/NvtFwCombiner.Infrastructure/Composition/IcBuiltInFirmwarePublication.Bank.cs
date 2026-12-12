// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwarePublication
{
    /// <summary>Projects bank definition and postbuild bindings before counterpart compilation.</summary>
    internal BuiltInFirmwareSourceResult<(string DefinitionHash, List<string> Bindings)> ReadBankPublicationBindings(
        CapabilityRouteIdentity identity, IcRuleSelection outer, IcPublishedRoute layoutRow,
        IcCatalogSelectionDeclaration layoutDeclaration, IcFactValue count)
    {
        TopologySelection topology = new(checked((int)IcRuleSelector.ParseInteger(count)), count.Text,
            TopologySelectionSource.Requested, "ic-count");
        IcRuleSelection local = IcRuleCompiler.SelectBankLocal(_catalog, outer, "a-bank", topology);
        IcPublishedRoute[] locals = FindDynamicBankLocals(identity, local);
        if (locals is not [IcPublishedRoute localRow] || localRow.Profiles is not [IcPublishedProfile localProfile] || localProfile.IcNumberInputMode is null ||
            local.Layout.Size.Length is not { } capacity)
        {
            return Missing<(string DefinitionHash, List<string> Bindings)>("Dynamic.Publication.DeclaredBankLocal");
        }
        BuiltInFirmwareSourceResult<IcRuleSelection> layoutResult = SelectDynamicDeclaration(
            new CapabilityRouteIdentity(identity.IcId, ExperienceIds.AbMerge, layoutRow.Publication.Axes.IcCountVariant,
                layoutRow.Publication.Axes.MapVariant), layoutDeclaration, layoutDeclaration.Facts, out _);
        if (layoutResult is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused layoutRefused)
        {
            return new BuiltInFirmwareSourceResult<(string DefinitionHash, List<string> Bindings)>.Refused(layoutRefused.Refusal);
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
            return new BuiltInFirmwareSourceResult<(string DefinitionHash, List<string> Bindings)>.Refused(postbuildRefused.Refusal);
        }
        LegacyCombinerPostbuildCommandPlan plan = postbuild.Require();
        List<string> bindings = ["bank-definition:" + hash, "postbuild-selector:" + plan.Selector.Token,
            "postbuild-plan:" + LegacyCombinerPostbuildPlanCompiler.CalculateIntegrityFingerprint(plan, capacity)];
        return new BuiltInFirmwareSourceResult<(string DefinitionHash, List<string> Bindings)>.Available((hash, bindings));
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

    /// <summary>Finds declared AB layouts associated with the bank publication.</summary>
    internal IcPublishedRoute[] FindDynamicBankLayouts(CapabilityRouteIdentity identity, IcPublishedRoute row)
    {
        return [.. _catalog.PublishedRoutes.Where(candidate => candidate.Publication.Axes.IcId == identity.IcId &&
            candidate.Publication.Axes.WorkflowId == ExperienceIds.AbMerge &&
            candidate.Profiles.Length == 1 && row.Profiles.Any(profile => profile.ProfileId == candidate.Profiles[0].ProfileId &&
                profile.ProfileVersion == candidate.Profiles[0].ProfileVersion) &&
            FindDynamicBankLayoutDeclarations(identity, candidate).Length != 0)];
    }

    /// <summary>Selects the exact declared common-format bank layout.</summary>
    internal IcCatalogSelectionDeclaration[] FindDynamicBankLayoutDeclarations(CapabilityRouteIdentity identity, IcPublishedRoute row)
    {
        CapabilityRouteIdentity layoutIdentity = new(identity.IcId, ExperienceIds.AbMerge,
            row.Publication.Axes.IcCountVariant, row.Publication.Axes.MapVariant);
        return [.. row.Publication.Selections.Where(declaration =>
        {
            BuiltInFirmwareSourceResult<IcRuleSelection> result = SelectDynamicDeclaration(layoutIdentity, declaration, declaration.Facts, out _);
            return result is BuiltInFirmwareSourceResult<IcRuleSelection>.Available selected &&
                IcBuiltInFirmwareRouteCompilation.DeclaredLayoutMapId(layoutIdentity, selected.Value) == identity.MapVariant &&
                MatchesDeclaredCommonAbFormat(selected.Value, identity.MapVariant) &&
                IcContractProjector.MatchesMapInputSelection(selected.Value, null, out _);
        })];
    }

    /// <summary>Checks a selection against its declared common AB format.</summary>
    internal static bool MatchesDeclaredCommonAbFormat(IcRuleSelection selection, string mapId)
    {
        IcMetadataProjection metadata = IcMetadataProjector.Project(selection.Layout);
        FirmwareAbFormatPolicy[] policies = [.. metadata.FormatPolicies];
        return policies.Length == 0 || (policies is [FirmwareAbFormatPolicy policy] &&
            policy.Variants.Any(variant => variant.MapId == mapId && variant.FormatId == policy.CommonFormatId) &&
            selection.Facts.TryGetValue("fields." + policy.ScopeId, out IcFactValue? format) && format.Text == policy.CommonFormatId);
    }

    /// <summary>Finds exact or count-selected declared bank-local publications.</summary>
    internal IcPublishedRoute[] FindDynamicBankLocals(CapabilityRouteIdentity identity, IcRuleSelection local)
    {
        IcPublishedRoute[] exact = [.. _catalog.PublishedRoutes.Where(candidate => candidate.Publication.Axes.IcId == identity.IcId &&
            candidate.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace && candidate.Profiles.Length == 1 &&
            candidate.Publication.Selections.Any(declaration => declaration.SourcePath == local.Ic.SourcePath &&
                declaration.BindingId == local.Binding.Id && declaration.LayoutId == local.Layout.Id && declaration.PlanId == local.Plan.Id))];
        return exact.Length != 0 ? exact : [.. _catalog.PublishedRoutes.Where(candidate =>
            candidate.Publication.Axes.IcId == identity.IcId && candidate.Publication.Axes.WorkflowId == ExperienceIds.CtrlRamReplace &&
            candidate.Profiles.Length == 1 && candidate.Publication.Selections.Any(declaration => MatchesCountSelectedBankLocal(candidate, declaration, local)))];
    }

    private bool MatchesCountSelectedBankLocal(IcPublishedRoute row, IcCatalogSelectionDeclaration declaration, IcRuleSelection local)
    {
        return declaration.SourcePath == local.Ic.SourcePath && declaration.BindingId == local.Binding.Id &&
            IcRuleSelector.SelectPublished(_catalog, row, declaration,
                ImmutableDictionary<string, IcFactValue>.Empty.Add("ic-count", local.Facts["ic-count"])) is
                IcFileResult<IcRuleSelection>.Success selected && selected.Value.Layout.Id == local.Layout.Id &&
            selected.Value.Plan.Id == local.Plan.Id;
    }

    /// <summary>Projects the exact postbuild plan declared for a selection.</summary>
    internal BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan> ReadDynamicPostbuild(
        IcRuleSelection selection, string icId)
    {
        IcRuleCatalog catalog = _catalog;
        IcStep[] active = [.. IcBuiltInFirmwareRouteCompilation.ActiveIntegritySteps(selection)];
        if (active is not [IcStep { Run: { } run }] ||
            !catalog.Invocations.TryGetValue(run, out IcInvocation? invocation) || invocation is not IcExternalInvocation external ||
            !selection.Facts.TryGetValue("ic-count", out IcFactValue? countFact))
        {
            return Missing<LegacyCombinerPostbuildCommandPlan>("Dynamic.Publication.PostbuildDeclaration");
        }
        try
        {
            BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>> projected = ReadPostbuildProfiles();
            if (projected is BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>>.Refused refused)
            {
                return new BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan>.Refused(refused.Refusal);
            }
            IReadOnlyList<LegacyCombinerPostbuildProfile> profiles = projected.Require();
            LegacyCombinerPostbuildProfile[] matches = [.. profiles.Where(profile =>
                profile.IcId == icId && profile.ProcessorId == external.InvocationId)];
            long count = IcRuleSelector.ParseInteger(countFact);
            LegacyCombinerPostbuildPlanSelector[] selectors = matches is [LegacyCombinerPostbuildProfile selectedProfile]
                ? [.. selectedProfile.PlanSelectors.Where(candidate => count >= candidate.MinimumCount && count <= candidate.MaximumCount)] : [];
            return matches is [LegacyCombinerPostbuildProfile owner] && selectors is [LegacyCombinerPostbuildPlanSelector selectedSelector]
                ? new BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan>.Available(owner.ResolvePlan(selectedSelector))
                : Missing<LegacyCombinerPostbuildCommandPlan>("Dynamic.Publication.ExactPostbuildSelector");
        }
        catch (InvalidDataException)
        {
            return Missing<LegacyCombinerPostbuildCommandPlan>("Dynamic.Publication.PostbuildEnvelope");
        }
    }

    /// <summary>Shares the admitted postbuild envelope only within this captured publication.</summary>
    internal BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>> ReadPostbuildProfiles()
    {
        return _postbuildProfiles.Value;
    }

    private BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>> ProjectPostbuildProfiles()
    {
        IcDisclosurePostbuildEnvelope[] envelopes = [.. _catalog.Ics.Values
            .Select(static ic => ic.DisclosurePostbuild).OfType<IcDisclosurePostbuildEnvelope>()];
        if (envelopes is not [IcDisclosurePostbuildEnvelope envelope])
        {
            return Missing<IReadOnlyList<LegacyCombinerPostbuildProfile>>("Dynamic.Publication.PostbuildDeclaration");
        }
        try
        {
            return new BuiltInFirmwareSourceResult<IReadOnlyList<LegacyCombinerPostbuildProfile>>.Available(
                BuiltInPostbuildProfileCatalog.Load(Encoding.UTF8.GetBytes(envelope.DocumentJson), envelope.SourceContentHash));
        }
        catch (InvalidDataException)
        {
            return Missing<IReadOnlyList<LegacyCombinerPostbuildProfile>>("Dynamic.Publication.PostbuildEnvelope");
        }
    }
}
