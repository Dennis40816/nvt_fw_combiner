// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using System.Text;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.ExternalTools;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadCtrlRamDynamicPublication(
        CapabilityRouteIdentity identity, IcPublishedRoute row)
    {
        if (row.DynamicPublication is not { } publication)
        {
            return Missing<CanonicalDynamicRoute>($"Routes[{identity.RouteId}].DynamicPublication.Counterparts");
        }
        if (row.Profiles is not [IcPublishedProfile profile])
        {
            return ReadBankDynamicPublication(identity, row, publication);
        }
        if (profile.IcNumberInputMode is null)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.Profile.IcNumberInputMode");
        }
        BuiltInFirmwareSourceResult<IcRuleSelection> selected = SelectDynamicDeclaration(identity,
            row.Publication.Selections[0], row.Publication.Selections[0].Facts);
        if (selected is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(refused.Refusal);
        }
        IcRuleSelection selection = selected.Require();
        BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan> postbuild = ReadDynamicPostbuild(selection, identity.IcId);
        if (postbuild is BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan>.Refused postbuildRefused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(postbuildRefused.Refusal);
        }
        if (selection.Layout.Size.Length is not { } capacity)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.PhysicalCapacity");
        }
        LegacyCombinerPostbuildCommandPlan plan = postbuild.Require();
        foreach (IcCatalogSelectionDeclaration additional in row.Publication.Selections.Skip(1))
        {
            BuiltInFirmwareSourceResult<IcRuleSelection> nextSelection = SelectDynamicDeclaration(identity, additional, additional.Facts);
            if (nextSelection is BuiltInFirmwareSourceResult<IcRuleSelection>.Refused nextRefused)
            {
                return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(nextRefused.Refusal);
            }
            BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan> next = ReadDynamicPostbuild(nextSelection.Require(), identity.IcId);
            if (next is BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan>.Refused nextPlanRefused)
            {
                return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(nextPlanRefused.Refusal);
            }
            if (nextSelection.Require().Layout.Size.Length != capacity || next.Require().Profile.ProcessorId != plan.Profile.ProcessorId ||
                next.Require().Selector.Token != plan.Selector.Token ||
                LegacyCombinerPostbuildPlanCompiler.CalculateIntegrityFingerprint(next.Require(), capacity) !=
                    LegacyCombinerPostbuildPlanCompiler.CalculateIntegrityFingerprint(plan, capacity))
            {
                return Missing<CanonicalDynamicRoute>("Dynamic.Publication.SelectionBindings");
            }
        }
        List<string> bindings =
        [
            "postbuild-processor:" + plan.Profile.ProcessorId,
            "postbuild-selector:" + plan.Selector.Token,
            "postbuild-plan:" + LegacyCombinerPostbuildPlanCompiler.CalculateIntegrityFingerprint(plan, capacity),
        ];
        BuiltInFirmwareSourceResult<MemoryLayoutContextMap?> memory = ReadDynamicCounterparts(identity, publication, bindings);
        if (memory is BuiltInFirmwareSourceResult<MemoryLayoutContextMap?>.Refused memoryRefused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(memoryRefused.Refusal);
        }
        BuiltInFirmwareSourceResult<IcCompilationIdentity> source = ProjectDynamicPublicationIdentity(identity, selection);
        return source is BuiltInFirmwareSourceResult<IcCompilationIdentity>.Refused sourceRefused
            ? new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(sourceRefused.Refusal)
            : PublishDynamicContract(identity, new CanonicalCapabilityCompilationContract(profile.ProfileId,
                profile.ProfileVersion, source.Require().UnitH3, [identity.MapVariant],
                CapabilityDefinitionFingerprint.RuntimeReferenceReplaceCompilerSemanticId, bindings), memory: memory.Require());
    }

    private BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan> ReadDynamicPostbuild(
        IcRuleSelection selection, string icId)
    {
        IcRuleCatalog catalog = _catalog.Value.Require();
        IcDisclosurePostbuildEnvelope[] envelopes = [.. catalog.Ics.Values
            .Select(static ic => ic.DisclosurePostbuild).OfType<IcDisclosurePostbuildEnvelope>()];
        IcStep[] active = [.. selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark))];
        if (envelopes is not [IcDisclosurePostbuildEnvelope envelope] || active is not [IcStep { Run: { } run }] ||
            !catalog.Invocations.TryGetValue(run, out IcInvocation? invocation) || invocation is not IcExternalInvocation external ||
            !selection.Facts.TryGetValue("ic-count", out IcFactValue? countFact))
        {
            return Missing<LegacyCombinerPostbuildCommandPlan>("Dynamic.Publication.PostbuildDeclaration");
        }
        try
        {
            IReadOnlyList<LegacyCombinerPostbuildProfile> profiles = BuiltInPostbuildProfileCatalog.Load(
                Encoding.UTF8.GetBytes(envelope.DocumentJson), envelope.SourceContentHash);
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

    private BuiltInFirmwareSourceResult<MemoryLayoutContextMap?> ReadDynamicCounterparts(
        CapabilityRouteIdentity identity, IcDynamicRoutePublication publication, List<string> bindings)
    {
        if (publication.ReportMetadataRoutes is [IcDynamicCounterpart reportCounterpart] &&
            publication.MemoryLayoutRoutes is [IcDynamicCounterpart memoryCounterpart] && reportCounterpart.MapId != memoryCounterpart.MapId)
        {
            return Missing<MemoryLayoutContextMap?>("Dynamic.Publication.CounterpartCoherence");
        }
        foreach (IcDynamicCounterpart counterpart in publication.ReportMetadataRoutes)
        {
            BuiltInFirmwareSourceResult<CanonicalCompiledRoute> result = ReadDynamicCounterpart(identity, counterpart);
            if (result is BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused refused)
            {
                return new BuiltInFirmwareSourceResult<MemoryLayoutContextMap?>.Refused(refused.Refusal);
            }
            MetadataPlanDefinition metadata = result.Require().MetadataPlan;
            if (metadata.SourceIdentity is not { } source || metadata.ReportProjections.Count == 0)
            {
                return Missing<MemoryLayoutContextMap?>("Dynamic.Publication.ReportMetadata.Source");
            }
            bindings.Add("report-metadata-profile:" + source.ProfileId + "@" + source.ProfileVersion);
            bindings.Add("report-metadata-bundle:" + source.TrustedDefinitionSha256);
            bindings.AddRange(metadata.ReportProjections.Select(static projection =>
                "report-metadata-slot:" + projection.SpaceId + "<-" + CompositionAddressSpaceIds.ReferenceBase));
            bindings.AddRange(metadata.Entries.Where(static entry => entry.Purposes.Contains(MetadataReferencePurpose.ReportClassification))
                .Select(static entry => "report-metadata-map:" + entry.ImageMap.MapId).Distinct(StringComparer.Ordinal));
        }
        if (publication.MemoryLayoutRoutes.IsEmpty)
        {
            return new BuiltInFirmwareSourceResult<MemoryLayoutContextMap?>.Available(null);
        }
        BuiltInFirmwareSourceResult<CanonicalCompiledRoute> memoryResult = ReadDynamicCounterpart(identity, publication.MemoryLayoutRoutes[0]);
        if (memoryResult is BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused memoryRefused)
        {
            return new BuiltInFirmwareSourceResult<MemoryLayoutContextMap?>.Refused(memoryRefused.Refusal);
        }
        CompiledComposition composition = memoryResult.Require().Composition;
        IPhysicalCompilationContext physical = composition.V2Details.Provenance.PhysicalContext;
        BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> families = ReadMetadataFamilies();
        if (families is BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused familiesRefused)
        {
            return new BuiltInFirmwareSourceResult<MemoryLayoutContextMap?>.Refused(familiesRefused.Refusal);
        }
        FirmwareImageMap[] maps = [.. families.Require().SelectMany(static family => family.Family.ImageMaps)
            .Where(map => map.MapId == physical.MapId && map.Applicability.MemberIds.Contains(identity.IcId, StringComparer.Ordinal))
            .Distinct()];
        if (maps is not [FirmwareImageMap map])
        {
            return Missing<MemoryLayoutContextMap?>("Dynamic.Publication.MemoryLayout.ExactMap");
        }
        MemoryLayoutContextMap context = new(identity.IcId, composition.V2Details.ProfileId, composition.V2Details.ProfileVersion,
            composition.V2Details.Provenance.DefinitionContentHash, map);
        bindings.AddRange(context.SemanticBindingIds);
        return new BuiltInFirmwareSourceResult<MemoryLayoutContextMap?>.Available(context);
    }

    private BuiltInFirmwareSourceResult<CanonicalCompiledRoute> ReadDynamicCounterpart(CapabilityRouteIdentity identity, IcDynamicCounterpart counterpart)
    {
        IcPublishedRoute? row = _catalog.Value.Require().PublishedRoutes.FirstOrDefault(candidate => candidate.RouteId == counterpart.RouteId &&
            candidate.Publication.Axes.IcId == identity.IcId && candidate.Publication.Axes.WorkflowId == ExperienceIds.StandardMerge);
        if (row is null)
        {
            return Missing<CanonicalCompiledRoute>("Dynamic.Publication.ExactStandardCounterpart");
        }
        CapabilityRouteIdentity sourceIdentity = new(identity.IcId, ExperienceIds.StandardMerge,
            row.Publication.Axes.IcCountVariant, row.Publication.Axes.MapVariant);
        return row.Publication.Axes.MapVariant == counterpart.MapId
            ? ReadCompiledRoute(sourceIdentity)
            : CompileMapBoundPublication(sourceIdentity, null, [], null, counterpart.MapId, null, declarationOnly: true);
    }

    private BuiltInFirmwareSourceResult<CanonicalDynamicRoute> PublishDynamicContract(CapabilityRouteIdentity identity,
        CanonicalCapabilityCompilationContract contract, CapabilityNumberChoice? number = null, MemoryLayoutContextMap? memory = null)
    {
        CanonicalCapabilityPolicyRoute? policy = _policy.Value.Routes.FirstOrDefault(route => route.Identity == identity);
        // Policy owns its reviewed pin. IC source identity is carried by the
        // compilation contract; executable-plan equality is still checked at compilation.
        return policy is null ? Missing<CanonicalDynamicRoute>("Dynamic.Publication.PolicyPin")
            : new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Available(new(policy.CapabilityFingerprint, contract, number,
                MemoryLayoutContext: memory));
    }
}
