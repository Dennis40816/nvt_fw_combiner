// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.IcFiles;

internal static partial class IcContractProjector
{
    // Materialization projects one compiler result. It never plans, fingerprints,
    // resolves a V2 bundle or admits publication independently of the source.
    internal static IcFileResult<CompiledComposition> ProjectDynamicComposition(
        IcRuleCatalog catalog, IcRuleSelection selection, IcCompiledRulePlan compiled, IcCompilationIdentity identity,
        IcPublishedProfile profile, string mapId, ImmutableArray<IcResolvedInput> inputs,
        TopologySelection? topology = null, ImmutableArray<FirmwareArtifactIdentity> capturedArtifacts = default,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap? physicalFacts = null)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(compiled);
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentNullException.ThrowIfNull(profile);
        return Capture<CompiledComposition>(selection, () =>
        {
            IcContractProjection projection = new IcProjectionIdentityMap(selection.Ic.IdentityAliases)
                .Translate(Project(selection, compiled, inputs, identity.MemberId));
            IcFileError? error = DynamicProjectionFailure(projection);
            if (error is not null)
            {
                return new IcFileResult<CompiledComposition>.Failure(error);
            }
            if (!selection.Layout.BankProcessing.IsEmpty)
            {
                return Missing<CompiledComposition>(selection, "Context.ReferenceBanks",
                    "bank materialization requires its layout and complete local compositions");
            }
            if (selection.Plan.Kind is ExperienceIds.CtrlRamReplace or ExperienceIds.GeneralReplace && profile.IcNumberInputMode is null)
            {
                return Missing<CompiledComposition>(selection, "Profile.IcNumberInputMode", "the profile must declare its input mode");
            }
            CompiledRegionAccessContract access = ((IcFileResult<CompiledRegionAccessContract>.Success)projection.RegionAccessContract).Value;
            V2CompilationContext context;
            if (selection.Plan.Kind == ExperienceIds.GeneralMerge)
            {
                context = new LogicalOutputV2CompilationContext(identity);
            }
            else
            {
                IcFileResult<IcPhysicalMapCompilationContext> physical = ProjectPhysicalContext(
                    selection, identity, mapId, topology, compiled.SourceEnvelope);
                if (physical is IcFileResult<IcPhysicalMapCompilationContext>.Failure failure)
                {
                    return new IcFileResult<CompiledComposition>.Failure(failure.Error);
                }
                IcPhysicalMapCompilationContext original = ((IcFileResult<IcPhysicalMapCompilationContext>.Success)physical).Value;
                if (((IcFileResult<FirmwareMapGeometry?>.Success)projection.MemoryGeometry).Value is not { } geometry)
                {
                    return Missing<CompiledComposition>(selection, "Context.Geometry", "a physical workflow is required");
                }
                if (selection.Plan.Kind == ExperienceIds.CtrlRamReplace && physicalFacts is null)
                {
                    return Missing<CompiledComposition>(selection, "Context.CapturedMetadata", "reference metadata must be resolved by its declared IC owner");
                }
                if (physicalFacts is not null && (physicalFacts.ImageMap.MapId != mapId || physicalFacts.MemberId != identity.MemberId ||
                    physicalFacts.ModeId != selection.Plan.Kind || !SameDynamicGeometry(geometry, physicalFacts.ImageMap.Geometry) ||
                    physicalFacts.CapacityBytes != geometry.CapacityBytes ||
                    !physicalFacts.ArtifactIdentities.SequenceEqual(capturedArtifacts.IsDefault ? [] : capturedArtifacts)))
                {
                    return Missing<CompiledComposition>(selection, "Context.CapturedMetadata.ExactSource", "physical facts must retain the exact capture and declarations");
                }
                geometry = physicalFacts?.ImageMap.Geometry ?? geometry;
                IcStep[] stages = [.. selection.Plan.Pre, .. selection.Plan.Steps, .. selection.Plan.Post];
                bool runtimeReference = selection.Plan.Kind is ExperienceIds.CtrlRamReplace or ExperienceIds.GeneralReplace;
                bool conditional = runtimeReference && (stages.Any(static step => step.Kind == IcStepKind.Integrity) ||
                    selection.Plan.Settings.Any(static setting => setting.Id == "recompute-header-crc" && setting.Type == "boolean"));
                string[] writeViews = runtimeReference ? ProjectProcessorWriteViews(catalog, selection, access, geometry) : [];
                context = new IcPhysicalMapCompilationContext(identity, selection.Plan.Kind, mapId,
                    geometry, original.Banks, physicalFacts?.TopologySelection ?? topology, compiled.SourceEnvelope, conditional, writeViews,
                    topologyRequirement: physicalFacts?.ImageMap.Applicability.TopologyRequirement ?? original.TopologyRequirement,
                    nvtEndFlagResolution: physicalFacts?.NvtEndFlagResolution,
                    resolvedMetadataStructures: physicalFacts?.ResolvedMetadataStructures,
                    displayName: physicalFacts?.DisplayName, metadataMap: physicalFacts is null ? null : ExtendDeclaredMetadataMap(
                        selection, physicalFacts.ImageMap, identity.MemberId,
                        profile.MetadataPlan.Where(binding => binding.MapId == mapId)
                            .Select(static binding => binding.StructureId!)),
                    metadataArtifactIdentity: capturedArtifacts is { IsDefault: false, Length: 1 } ? capturedArtifacts[0] : null,
                    capturedArtifacts: capturedArtifacts.IsDefault ? [] : capturedArtifacts, resolvedMap: physicalFacts);
                access = RetainCanonicalRegions(access, geometry);
            }
            CompiledProfilePromotion promotion = ProjectDynamicPromotion(profile);
            V2CompilationProvenance provenance = new(identity, context, promotion, profile.EvidenceRefs,
                compiled.Validations, []);
            CompiledAdditionalDelivery[] deliveries = ProjectDynamicDeliveries(selection, profile, context,
                ((IcFileResult<CompiledOutputNamingRequirement>.Success)projection.OutputNamingRequirement).Value);
            V2CompiledCompositionDetails details = new(profile.ProfileId, profile.ProfileVersion, selection.Plan.Kind,
                selection.Plan.Initial.Kind == IcInitialKind.Clone ? CompositionKind.Replace : CompositionKind.Merge,
                provenance, ((IcFileResult<CompiledInputContract>.Success)projection.InputContract).Value,
                access, ((IcFileResult<CompiledOutputNamingRequirement>.Success)projection.OutputNamingRequirement).Value,
                profile.IcNumberInputMode, additionalDeliveries: deliveries, ab: profile.Ab);
            return new IcFileResult<CompiledComposition>.Success(V2CompositionPlanCompiler.MaterializeComposition(compiled.Plan, details,
                promotion.Stage == CompiledProfilePromotionStage.Supported));
        });
    }

    private static bool SameDynamicGeometry(FirmwareMapGeometry left, FirmwareMapGeometry right)
    {
        return left.AddressSpaceId == right.AddressSpaceId && left.CapacityBytes == right.CapacityBytes &&
            left.Regions.Count == right.Regions.Count && left.Regions.Zip(right.Regions).All(static pair =>
                pair.First.RegionId == pair.Second.RegionId && pair.First.ParentRegionId == pair.Second.ParentRegionId &&
                pair.First.Owner == pair.Second.Owner && pair.First.Kind == pair.Second.Kind && pair.First.Range == pair.Second.Range &&
                pair.First.WriteConstraint == pair.Second.WriteConstraint && pair.First.Alignment == pair.Second.Alignment);
    }

    private static string[] ProjectProcessorWriteViews(IcRuleCatalog catalog, IcRuleSelection selection,
        CompiledRegionAccessContract access, FirmwareMapGeometry geometry)
    {
        List<string> ids = [];
        Dictionary<string, FirmwareRegion> regions = geometry.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);
        foreach (IcStep step in selection.Plan.Pre.Concat(selection.Plan.Steps).Concat(selection.Plan.Post)
            .Where(step => step.Kind == IcStepKind.Integrity && IcRuleSelector.Matches(step.When, selection.Facts, step.Mark)))
        {
            if (step.Run is null || catalog.Invocations[step.Run] is not IcExternalInvocation invocation)
            {
                throw NamingError(step.Mark, "Context.ProcessorDeclaration");
            }
            IcEndpoint[] endpoints = invocation.Placement is { } placement
                ? [.. invocation.MayWrite, placement.Within] : [.. invocation.MayWrite];
            foreach (IcEndpoint endpoint in endpoints)
            {
                IcAddressedRange range = IcRuleRanges.Resolve(selection.Layout, endpoint);
                CompiledResolvedPhysicalView[] views = [.. access.ResolvedViews.Where(view =>
                    view.Range == range.Range && view.AddressSpaceId == range.Space)];
                if (views.Length == 0 && invocation.Placement?.Within == endpoint)
                {
                    // A placement search may span the active DiffDLM range and
                    // its declared authority tail. Retain the complete view
                    // inside that search before considering an enclosing view.
                    views = [.. access.ResolvedViews.Where(view =>
                        view.AddressSpaceId == range.Space && range.Range.Contains(view.Range))];
                }
                if (views.Length == 0 && CompiledRegionAccessContract.TryResolveGoverningRegionChain(range.Range, regions, out FirmwareRegion[] chain))
                {
                    // A partial processor write retains its declared physical view.
                    // The compiled invocation alone owns the narrower write ranges.
                    FirmwareRegion governing = chain[^1];
                    views = [.. access.ResolvedViews.Where(view => view.AddressSpaceId == range.Space &&
                        view.Range == governing.Range && view.GoverningRegionChain[^1].RegionId == governing.RegionId)];
                }
                if (views is not [CompiledResolvedPhysicalView view])
                {
                    throw NamingError(step.Mark, "Context.ProcessorWriteViews.ExactDeclaration");
                }
                if (!ids.Contains(view.ViewId, StringComparer.Ordinal))
                {
                    ids.Add(view.ViewId);
                }
            }
        }
        return [.. ids];
    }

    private static IcFileError? DynamicProjectionFailure(IcContractProjection projection)
    {
        return (projection.InputContract as IcFileResult<CompiledInputContract>.Failure)?.Error ??
            (projection.RegionAccessContract as IcFileResult<CompiledRegionAccessContract>.Failure)?.Error ??
            (projection.OutputNamingRequirement as IcFileResult<CompiledOutputNamingRequirement>.Failure)?.Error ??
            (projection.MemoryGeometry as IcFileResult<FirmwareMapGeometry?>.Failure)?.Error ??
            (projection.Context as IcFileResult<CompositionContextFacts>.Failure)?.Error;
    }

    private static CompiledProfilePromotion ProjectDynamicPromotion(IcPublishedProfile profile)
    {
        return new CompiledProfilePromotion(ParseDynamicDeclaredEnum<CompiledProfilePromotionStage>(profile.Promotion.Stage),
            profile.Promotion.Blockers.Select(blocker => new CompiledProfilePromotionBlocker(blocker.BlockerId,
                ParseDynamicDeclaredEnum<CompiledProfilePromotionBlockerKind>(blocker.Kind), blocker.Reason, blocker.EvidenceRefs)));
    }

    private static T ParseDynamicDeclaredEnum<T>(string value) where T : struct, Enum
    {
        return Enum.TryParse(value.Replace("-", string.Empty, StringComparison.Ordinal), true, out T parsed) && Enum.IsDefined(parsed)
            ? parsed : throw new ArgumentException("Unsupported declared promotion value: " + value, nameof(value));
    }
}
