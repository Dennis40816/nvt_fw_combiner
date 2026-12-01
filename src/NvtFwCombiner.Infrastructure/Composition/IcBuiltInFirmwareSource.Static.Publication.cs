// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles;
using NvtFwCombiner.Profiles.IcFiles;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Infrastructure.Composition;

internal sealed partial class IcBuiltInFirmwareSource
{
    private BuiltInFirmwareSourceResult<CanonicalCompiledRoute> ReadStaticProduct(CapabilityRouteIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (_catalog.Value is BuiltInFirmwareSourceResult<IcRuleCatalog>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(refused.Refusal);
        }
        if (ValidateDeclaredAssociation() is { } association)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(association);
        }
        IcPublishedRoute? row = _catalog.Value.Require().PublishedRoutes.FirstOrDefault(route =>
            route.RouteId == identity.RouteId && route.Publication.Axes == new IcCatalogRouteAxes(
                identity.IcId, identity.WorkflowId, identity.IcCountVariant, identity.MapVariant));
        CanonicalCapabilityPolicyRoute? policy = _policy.Value.Routes.FirstOrDefault(route => route.Identity == identity);
        if (row is null || policy is null)
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].CanonicalPublication");
        }
        if (identity.WorkflowId is not (ExperienceIds.StandardMerge or ExperienceIds.AbMerge) ||
            row.Publication.Selections.Length != 1)
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].StaticSelection");
        }
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(_catalog.Value.Require(),
            identity.IcId, declaration.BindingId, declaration.Facts);
        if (selected is IcFileResult<IcRuleSelection>.Failure selectionFailure)
        {
            return StaticProjectionFailure<CanonicalCompiledRoute>(identity, selectionFailure.Error);
        }
        IcRuleSelection selection = ((IcFileResult<IcRuleSelection>.Success)selected).Value;
        if (selection.Ic.SourcePath != declaration.SourcePath || selection.Layout.Id != declaration.LayoutId ||
            selection.Plan.Id != declaration.PlanId || selection.Plan.Kind != identity.WorkflowId)
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].ExactSelection");
        }
        if (row.Profiles.Any(static profile => profile.SourceEnvelopeScope is null))
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].CompilationContract.SourceEnvelopeScope");
        }
        if (_compilation.IsRuntimeDynamic(identity))
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].StaticSelection");
        }
        try
        {
            return CompileStaticProduct(identity, row, policy, declaration, selection);
        }
        catch (IcBindingException exception)
        {
            return StaticProjectionFailure<CanonicalCompiledRoute>(identity, exception.Error);
        }
        catch (ArgumentException exception)
        {
            return StaticProjectionFailure<CanonicalCompiledRoute>(identity, new IcFileError(
                IcFileErrorCode.InvalidCompilation, selection.Plan.Mark, "StaticProduct", exception.Message));
        }
        catch (OverflowException)
        {
            return StaticProjectionFailure<CanonicalCompiledRoute>(identity, new IcFileError(
                IcFileErrorCode.RangeOverflow, selection.Plan.Mark, "StaticProduct"));
        }
    }

    private BuiltInFirmwareSourceResult<CanonicalCompiledRoute> CompileStaticProduct(
        CapabilityRouteIdentity identity, IcPublishedRoute row, CanonicalCapabilityPolicyRoute policy,
        IcCatalogSelectionDeclaration declaration, IcRuleSelection selection)
    {
        if (row.Profiles is not [IcPublishedProfile { StaticTrace: not null }])
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].StaticTrace");
        }
        IcRuleCompileRequest request = StaticCompileRequest(selection);
        BuiltInFirmwareSourceResult<IcPublishedPlanBinding> admission = CompilePublishedPlanBinding(identity, declaration, request);
        if (admission is BuiltInFirmwareSourceResult<IcPublishedPlanBinding>.Refused refused)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(refused.Refusal);
        }
        IcPublishedPlanBinding binding = admission.Require();
        BuiltInFirmwareSourceResult<IcCatalogRouteFacts> joined = ReadRuntimeSelections(identity, [binding]);
        if (joined is BuiltInFirmwareSourceResult<IcCatalogRouteFacts>.Refused joinRefusal)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(joinRefusal.Refusal);
        }
        IcFileResult<IcCompiledRulePlan> result = IcRuleCompiler.Compile(_catalog.Value.Require(), selection, request);
        if (result is IcFileResult<IcCompiledRulePlan>.Failure compileFailure)
        {
            return StaticProjectionFailure<CanonicalCompiledRoute>(identity, compileFailure.Error);
        }
        IcCompiledRulePlan compiled = ((IcFileResult<IcCompiledRulePlan>.Success)result).Value;
        return !binding.Matches(identity.RouteId, joined.Require().Selections[0]) ||
            binding.PlanFingerprint != CompiledComposition.FingerprintRulePlan(compiled.Plan)
            ? Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].CompilationContract.CurrentPlanBinding")
            : row.Profiles is not [IcPublishedProfile profile] || identity.IcCountVariant != "selector-free"
            ? Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].StaticProfile/Topology")
            : MaterializeStaticProduct(identity, profile, policy, selection, compiled, request, binding);
    }

    private BuiltInFirmwareSourceResult<CanonicalCompiledRoute> MaterializeStaticProduct(
        CapabilityRouteIdentity identity, IcPublishedProfile profile, CanonicalCapabilityPolicyRoute policy,
        IcRuleSelection selection, IcCompiledRulePlan compiled, IcRuleCompileRequest request, IcPublishedPlanBinding binding)
    {
        IcContractProjection projection = IcContractProjector.Project(selection, compiled, request.Inputs);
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
        BuiltInIcTreeCapture capture = _capture.Value.Capture ??
            throw new InvalidOperationException("An admitted IC catalog requires its captured source.");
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
        CompiledAdditionalDelivery[] deliveries = identity.WorkflowId == ExperienceIds.AbMerge &&
            naming.Value.RendererKind == CompiledOutputNameRendererKind.AbCodeV1
            ? AbAdditionalDeliveryCompiler.Create(context.Geometry.Regions, context.CapacityBytes) : [];
        if (identity.WorkflowId == ExperienceIds.AbMerge && (profile.Ab is null || deliveries.Length == 0))
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].Profile.Ab/AdditionalDeliveries");
        }
        V2CompilationProvenance provenance = new(context.IcIdentity ??
            throw new InvalidOperationException("An IC physical context requires its source identity."), context,
            StaticPromotion(profile), profile.EvidenceRefs, compiled.Validations, []);
        V2CompiledCompositionDetails details = new(profile.ProfileId, profile.ProfileVersion, identity.WorkflowId,
            CompositionKind.Merge, provenance, inputs.Value, RetainStaticRegions(access.Value, context.Geometry), naming.Value,
            additionalDeliveries: deliveries, ab: profile.Ab);
        CompiledComposition composition = V2CompositionPlanCompiler.MaterializeComposition(
            compiled.Plan, details, profile.Promotion.Stage == "supported");
        return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available(new(
            policy.CapabilityFingerprint, composition.BindCapabilityFingerprint(policy.CapabilityFingerprint), metadata.Require()));
    }

    internal static IcRuleCompileRequest StaticCompileRequest(IcRuleSelection selection)
    {
        IcViewContract contract = selection.Contract ?? throw StaticMissing(selection, "InputContract.Declaration");
        ImmutableArray<IcResolvedInput>.Builder inputs = ImmutableArray.CreateBuilder<IcResolvedInput>();
        foreach (string slot in selection.Plan.UsesInputs)
        {
            IcInput input = selection.Layout.Inputs[slot];
            IcInputBinding[] bindings = [.. contract.Bindings.Where(candidate => candidate.SourceInput == slot)];
            if (bindings is not [IcInputBinding binding])
            {
                throw StaticMissing(selection, $"InputContract.Slots[{slot}].SingletonBinding");
            }
            long? length = input.Sizes is [long exact] ? exact :
                input.TooLong == "coverage-warning" || input.Padding is not null ? input.MinimumLength :
                input.MinimumLength == input.MaximumLength ? input.MinimumLength : null;
            if (length is not > 0)
            {
                throw StaticMissing(selection, $"InputContract.Slots[{slot}].StaticLength");
            }
            inputs.Add(new IcResolvedInput(binding.Definition.AddressSpaceId, slot, length.Value));
        }
        return new IcRuleCompileRequest(inputs.ToImmutable(), [], []);
    }

    private static CompiledRegionAccessContract RetainStaticRegions(CompiledRegionAccessContract access, FirmwareMapGeometry geometry)
    {
        Dictionary<string, FirmwareRegion> regions = geometry.Regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal);
        return new CompiledRegionAccessContract(access.Requirements.Select(requirement => new CompiledRegionAccessRequirement(
            requirement.RegionId, requirement.Access, requirement.Reason, requirement.AllowedSubregionIds,
            requirement.GoverningRegionChain.Select(region => regions[region.RegionId]))),
            access.ResolvedViews.Select(view => new CompiledResolvedPhysicalView(view.ViewId, view.AddressSpaceId, view.Range,
                view.GoverningRegionChain.Select(region => regions[region.RegionId]))));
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

    internal static IcBindingException StaticMissing(IcRuleSelection selection, string fact)
    {
        return new IcBindingException(new IcFileError(IcFileErrorCode.MissingFact, selection.Plan.Mark, fact));
    }

    private static BuiltInFirmwareSourceResult<T>.Refused StaticProjectionFailure<T>(CapabilityRouteIdentity identity, IcFileError error)
    {
        return new(new BuiltInFirmwareSourceRefusal(error.Code == IcFileErrorCode.MissingFact
            ? BuiltInFirmwareSourceRefusalKind.MissingFact : BuiltInFirmwareSourceRefusalKind.ProjectionRejected,
            $"Routes[{identity.RouteId}].{error.Subject}", error));
    }
}
