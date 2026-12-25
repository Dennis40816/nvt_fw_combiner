// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwarePublication
{
    // Feature: NfcLdcVersionNaming
    internal bool LdcVersionNamingEnabled(string icId)
    {
        return Features.IsEnabled(icId, FeatureScope.Naming, "NfcLdcVersionNaming");
    }

    /// <summary>Materializes a static publication from its admitted compiled plan.</summary>
    internal BuiltInFirmwareSourceResult<CanonicalCompiledRoute> MaterializeStaticProduct(
        CapabilityRouteIdentity identity, IcPublishedProfile profile,
        IcRuleSelection selection, IcCompiledRulePlan compiled, IcRuleCompileRequest request, IcPublishedPlanBinding binding)
    {
        IcContractProjection projection = IcContractProjector.Project(selection, compiled, request.Inputs,
            ldcVersionNamingEnabled: LdcVersionNamingEnabled(identity.IcId));
        if (projection.InputContract is not IcFileResult<CompiledInputContract>.Success inputs)
        {
            return StaticProjectionFailure<CanonicalCompiledRoute>(identity,
                ((IcFileResult<CompiledInputContract>.Failure)projection.InputContract).Error);
        }
        if (projection.RegionAccessContract is not IcFileResult<CompiledRegionAccessContract>.Success access)
        {
            return StaticProjectionFailure<CanonicalCompiledRoute>(identity,
                ((IcFileResult<CompiledRegionAccessContract>.Failure)projection.RegionAccessContract).Error);
        }
        if (projection.OutputNamingRequirement is not IcFileResult<CompiledOutputNamingRequirement>.Success naming)
        {
            return StaticProjectionFailure<CanonicalCompiledRoute>(identity,
                ((IcFileResult<CompiledOutputNamingRequirement>.Failure)projection.OutputNamingRequirement).Error);
        }
        BuiltInIcTreeCapture capture = _capture;
        IcFileResult<IcCompilationIdentity> projectedIdentity = IcContractProjector.ProjectIdentity(selection,
            identity.IcId, capture.ReceiptSha256, capture.Identity, capture.FileHashes, capture.UnitHashes);
        if (projectedIdentity is IcFileResult<IcCompilationIdentity>.Failure identityFailure)
        {
            return StaticProjectionFailure<CanonicalCompiledRoute>(identity, identityFailure.Error);
        }
        BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext> physical = CreateStaticContext(
            identity, profile, selection, ((IcFileResult<IcCompilationIdentity>.Success)projectedIdentity).Value);
        if (physical is BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext>.Refused contextFailure)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(contextFailure.Refusal);
        }
        IcPhysicalMapCompilationContext context = physical.Require();
        BuiltInFirmwareSourceResult<MetadataPlanDefinition> metadata = CreateStaticMetadata(identity, selection, profile,
            context, inputs.Value, binding);
        if (metadata is BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Refused metadataRefusal)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(metadataRefusal.Refusal);
        }
        bool additionalFlashCodeEnabled = Features.IsEnabled(identity.IcId, FeatureScope.FlashOutput, "NfcAbAdditionalFlashCode");
        CompiledAdditionalDelivery[] deliveries = identity.WorkflowId == ExperienceIds.AbMerge &&
            naming.Value.IsAbFlashCode
            ? AbAdditionalDeliveryCompiler.Create(context.Geometry.Regions, context.CapacityBytes, namedRegionId: null,
                additionalFlashCodeEnabled, selection.Layout.AdditionalDeliveryFill) : [];
        if (identity.WorkflowId == ExperienceIds.AbMerge && (profile.Ab is null || (additionalFlashCodeEnabled && deliveries.Length == 0)))
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].Profile.Ab/AdditionalDeliveries");
        }
        V2CompilationProvenance provenance = new(context.IcIdentity ??
            throw new InvalidOperationException("An IC physical context requires its source identity."), context,
            StaticPromotion(profile), profile.EvidenceRefs, compiled.Validations, []);
        V2CompiledCompositionDetails details = new(profile.ProfileId, profile.ProfileVersion, identity.WorkflowId,
            CompositionKind.Merge, provenance, inputs.Value, IcContractProjector.RetainCanonicalRegions(access.Value, context.Geometry), naming.Value,
            additionalDeliveries: deliveries, ab: profile.Ab);
        CompiledComposition composition = CompositionOperationAdmission.MaterializeComposition(
            compiled.Plan, details, profile.Promotion.Stage == "supported");
        string fingerprint = ComputeMapBoundFingerprint(identity, composition);
        return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available(new(
            fingerprint, composition.BindCapabilityFingerprint(fingerprint), metadata.Require()));
    }

    /// <summary>Computes the canonical map-bound capability fingerprint.</summary>
    internal static string ComputeMapBoundFingerprint(CapabilityRouteIdentity identity, CompiledComposition composition)
    {
        V2CompiledCompositionDetails details = composition.V2Details;
        return CapabilityDefinitionFingerprint.Compute(identity, details.ProfileId, details.ProfileVersion,
            details.Provenance.DefinitionContentHash, [identity.MapVariant], CapabilityDefinitionFingerprint.MapBoundCompilerSemanticId,
            details.InputContract.SelectionGroups.SelectMany(static group => group.MemberSlotIds));
    }

    /// <summary>Projects declared static input lengths into the shared compile request.</summary>
    internal static IcRuleCompileRequest StaticCompileRequest(IcRuleSelection selection)
    {
        IcViewContract contract = selection.Contract ??
            IcDocument.Refuse<IcViewContract>(StaticMissing(selection, "InputContract.Declaration"));
        ImmutableArray<IcResolvedInput>.Builder inputs = ImmutableArray.CreateBuilder<IcResolvedInput>();
        foreach (string slot in selection.Plan.UsesInputs)
        {
            IcInput input = selection.Layout.Inputs[slot];
            IcInputBinding[] bindings = [.. contract.Bindings.Where(candidate => candidate.SourceInput == slot)];
            if (bindings is not [IcInputBinding binding])
            {
                return IcDocument.Refuse<IcRuleCompileRequest>(StaticMissing(selection, $"InputContract.Slots[{slot}].SingletonBinding"));
            }
            long? length = input.Sizes is [long exact] ? exact :
                input.TooLong == "coverage-warning" || input.Padding is not null ? input.MinimumLength :
                input.MinimumLength == input.MaximumLength ? input.MinimumLength : null;
            if (length is not > 0)
            {
                return IcDocument.Refuse<IcRuleCompileRequest>(StaticMissing(selection, $"InputContract.Slots[{slot}].StaticLength"));
            }
            inputs.Add(new IcResolvedInput(binding.Definition.AddressSpaceId, slot, length.Value));
        }
        return new IcRuleCompileRequest(inputs.ToImmutable(), [], []);
    }

    private static CompiledProfilePromotion StaticPromotion(IcPublishedProfile profile)
    {
        if (!Enum.TryParse(profile.Promotion.Stage.Replace("-", string.Empty, StringComparison.Ordinal),
            true, out CompiledProfilePromotionStage stage) || !Enum.IsDefined(stage))
        {
            throw new ArgumentException("Unknown IC profile promotion stage.", nameof(profile));
        }
        CompiledProfilePromotionBlocker[] blockers = [.. profile.Promotion.Blockers.Select(blocker =>
        {
            return !Enum.TryParse(blocker.Kind.Replace("-", string.Empty, StringComparison.Ordinal),
                true, out CompiledProfilePromotionBlockerKind kind) || !Enum.IsDefined(kind)
                ? throw new ArgumentException("Unknown IC profile promotion blocker.", nameof(profile))
                : new CompiledProfilePromotionBlocker(blocker.BlockerId, kind, blocker.Reason, blocker.EvidenceRefs);
        })];
        return new CompiledProfilePromotion(stage, blockers);
    }

    /// <summary>Creates the missing-declaration binding error.</summary>
    internal static IcFileError StaticMissing(IcRuleSelection selection, string fact)
    {
        return new IcFileError(IcFileErrorCode.MissingFact, selection.Plan.Mark, fact);
    }

    /// <summary>Preserves the static projection error category and route subject.</summary>
    internal static BuiltInFirmwareSourceResult<T>.Refused StaticProjectionFailure<T>(CapabilityRouteIdentity identity, IcFileError error)
    {
        return new(new BuiltInFirmwareSourceRefusal(error.Code == IcFileErrorCode.MissingFact
            ? BuiltInFirmwareSourceRefusalKind.MissingFact : BuiltInFirmwareSourceRefusalKind.ProjectionRejected,
            $"Routes[{identity.RouteId}].{error.Subject}", error));
    }

    private BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext> CreateStaticContext(
        CapabilityRouteIdentity identity, IcPublishedProfile profile, IcRuleSelection selection,
        IcCompilationIdentity compilationIdentity)
    {
        if (profile.MetadataPlan.IsDefaultOrEmpty || profile.MetadataPlan[0].Source is not { } source)
        {
            return Missing<IcPhysicalMapCompilationContext>($"Routes[{identity.RouteId}].MetadataPlan.ExactMapSource");
        }
        BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>> families = ReadMetadataFamilies();
        if (families is BuiltInFirmwareSourceResult<ImmutableArray<IcProjectedMetadataFamily>>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext>.Refused(refused.Refusal);
        }
        IcProjectedMetadataFamily[] owners = [.. RouteDeclaredFamilies(families.Require(), source)];
        if (owners is not [IcProjectedMetadataFamily owner] || profile.MetadataPlan.Any(binding =>
            binding.Source != source || binding.MapId != identity.MapVariant))
        {
            return Missing<IcPhysicalMapCompilationContext>($"Routes[{identity.RouteId}].MetadataPlan.ExactMapSource");
        }
        FirmwareMapResolutionResult resolved = owner.Family.ResolveMapWithinForProfile(new FirmwareMapResolutionInputs(
            identity.IcId, identity.WorkflowId, selection.Layout.Size.Length ?? 0, null, []),
            new HashSet<string>(StringComparer.Ordinal) { identity.MapVariant }, new HashSet<string>(StringComparer.Ordinal));
        if (resolved.ResolvedMap is not { } facts)
        {
            return Missing<IcPhysicalMapCompilationContext>($"Routes[{identity.RouteId}].Context.StaticMapResolution");
        }
        IcFileResult<IcPhysicalMapCompilationContext> projected = IcContractProjector.ProjectStaticPhysicalContext(
            selection, compilationIdentity, facts, profile.MetadataPlan.Select(static binding => binding.StructureId!));
        return projected is IcFileResult<IcPhysicalMapCompilationContext>.Success success
            ? new BuiltInFirmwareSourceResult<IcPhysicalMapCompilationContext>.Available(success.Value)
            : StaticProjectionFailure<IcPhysicalMapCompilationContext>(identity,
                ((IcFileResult<IcPhysicalMapCompilationContext>.Failure)projected).Error);
    }
}
