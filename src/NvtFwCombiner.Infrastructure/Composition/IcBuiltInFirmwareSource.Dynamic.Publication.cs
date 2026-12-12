// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.IcFiles;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<CanonicalDynamicRoute> ReadCtrlRamDynamicPublication(
        CapabilityRouteIdentity identity, (IcPublishedRoute Route, IcCatalogRouteFacts Facts) published)
    {
        (IcPublishedRoute row, IcCatalogRouteFacts facts) = published;
        if (row.DynamicPublication is not { } publication)
        {
            return Missing<CanonicalDynamicRoute>($"Routes[{identity.RouteId}].DynamicPublication.Counterparts");
        }
        if (row.Profiles is not [IcPublishedProfile profile])
        {
            return ReadBankDynamicPublication(identity, row, publication, facts.Selections[0].Selection);
        }
        if (profile.IcNumberInputMode is null)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.Profile.IcNumberInputMode");
        }
        IcRuleSelection selection = facts.Selections[0].Selection;
        BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan> postbuild = Publication.ReadDynamicPostbuild(selection, identity.IcId);
        if (postbuild is BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan>.Refused postbuildRefused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(postbuildRefused.Refusal);
        }
        if (selection.Layout.Size.Length is not { } capacity)
        {
            return Missing<CanonicalDynamicRoute>("Dynamic.Publication.PhysicalCapacity");
        }
        LegacyCombinerPostbuildCommandPlan plan = postbuild.Require();
        foreach (IcCatalogSelectedFacts additional in facts.Selections.Skip(1))
        {
            BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan> next = Publication.ReadDynamicPostbuild(additional.Selection, identity.IcId);
            if (next is BuiltInFirmwareSourceResult<LegacyCombinerPostbuildCommandPlan>.Refused nextPlanRefused)
            {
                return new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(nextPlanRefused.Refusal);
            }
            if (additional.Selection.Layout.Size.Length != capacity || next.Require().Profile.ProcessorId != plan.Profile.ProcessorId ||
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
        BuiltInFirmwareSourceResult<IcCompilationIdentity> source = Publication.ProjectDynamicPublicationIdentity(identity, selection);
        return source is BuiltInFirmwareSourceResult<IcCompilationIdentity>.Refused sourceRefused
            ? new BuiltInFirmwareSourceResult<CanonicalDynamicRoute>.Refused(sourceRefused.Refusal)
            : Publication.PublishDynamicContract(identity, new CanonicalCapabilityCompilationContract(profile.ProfileId,
                profile.ProfileVersion, source.Require().UnitH3, [identity.MapVariant],
                CapabilityDefinitionFingerprint.RuntimeReferenceReplaceCompilerSemanticId, bindings), memory: memory.Require());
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
        if (physical is not IcPhysicalMapCompilationContext { ResolvedMap.ImageMap: { } map } || map.MapId != physical.MapId ||
            !map.Applicability.MemberIds.Contains(identity.IcId, StringComparer.Ordinal))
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
        if (_catalog.Value.Require().FindPublishedRoute(counterpart.RouteId)?.Route is not { } row ||
            row.Publication.Axes.IcId != identity.IcId || row.Publication.Axes.WorkflowId != ExperienceIds.StandardMerge)
        {
            return Missing<CanonicalCompiledRoute>("Dynamic.Publication.ExactStandardCounterpart");
        }
        CapabilityRouteIdentity sourceIdentity = new(identity.IcId, ExperienceIds.StandardMerge,
            row.Publication.Axes.IcCountVariant, row.Publication.Axes.MapVariant);
        return Compilation.CompileMapBoundPublication(sourceIdentity, null, [], null, counterpart.MapId, null, declarationOnly: true);
    }

}
