// Copyright (c) 2026. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Infrastructure.IcFiles;
using NvtFwCombiner.Profiles.IcFiles;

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
        if (HasUndeclaredEnvelopeScope(row, selection))
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].CompilationContract.SourceEnvelopeScope");
        }
        if (selection.Layout.SourceEnvelope is not null || selection.Contract is { Groups.IsEmpty: false })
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
        if (!binding.Matches(identity.RouteId, joined.Require().Selections[0]) ||
            binding.PlanFingerprint != CompiledComposition.FingerprintRulePlan(compiled.Plan))
        {
            return Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].CompilationContract.CurrentPlanBinding");
        }
        // AB header symmetry and deliveries are profile facts. Bank geometry
        // alone cannot supply either declaration.
        return identity.WorkflowId == ExperienceIds.AbMerge
            ? Missing<CanonicalCompiledRoute>($"Routes[{identity.RouteId}].Profile.Ab/AdditionalDeliveries")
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
        IcFileResult<IcPhysicalMapCompilationContext> physical = IcContractProjector.ProjectPhysicalContext(
            selection, ((IcFileResult<IcCompilationIdentity>.Success)projectedIdentity).Value, identity.MapVariant);
        if (physical is IcFileResult<IcPhysicalMapCompilationContext>.Failure contextFailure)
        {
            return StaticProjectionFailure<CanonicalCompiledRoute>(identity, contextFailure.Error);
        }
        IcPhysicalMapCompilationContext context = ((IcFileResult<IcPhysicalMapCompilationContext>.Success)physical).Value;
        BuiltInFirmwareSourceResult<MetadataPlanDefinition> metadata = CreateStaticMetadata(identity, selection, profile,
            context, inputs.Value, binding);
        if (metadata is BuiltInFirmwareSourceResult<MetadataPlanDefinition>.Refused metadataRefusal)
        {
            return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Refused(metadataRefusal.Refusal);
        }
        V2CompilationProvenance provenance = new(context.IcIdentity ??
            throw new InvalidOperationException("An IC physical context requires its source identity."), context,
            StaticPromotion(profile), profile.EvidenceRefs, compiled.Validations, []);
        V2CompiledCompositionDetails details = new(profile.ProfileId, profile.ProfileVersion, identity.WorkflowId,
            CompositionKind.Merge, provenance, inputs.Value, RetainStaticRegions(access.Value, context.Geometry), naming.Value);
        CompiledComposition composition = profile.Promotion.Stage == "supported"
            ? CompiledComposition.CreateV2RuntimeExecutable(compiled.Plan, details)
            : CompiledComposition.CreateV2(compiled.Plan, details);
        return new BuiltInFirmwareSourceResult<CanonicalCompiledRoute>.Available(new(
            policy.CapabilityFingerprint, composition.BindCapabilityFingerprint(policy.CapabilityFingerprint), metadata.Require()));
    }

    private static IcRuleCompileRequest StaticCompileRequest(IcRuleSelection selection)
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

    private static IcBindingException StaticMissing(IcRuleSelection selection, string fact)
    {
        return new IcBindingException(new IcFileError(IcFileErrorCode.MissingFact, selection.Plan.Mark, fact));
    }

    private bool IsDeclaredRuntimeDynamic(CapabilityRouteIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        IcRuleCatalog catalog = _catalog.Value.Require();
        IcPublishedRoute? row = catalog.PublishedRoutes.FirstOrDefault(route => route.RouteId == identity.RouteId &&
            route.Publication.Axes == new IcCatalogRouteAxes(identity.IcId, identity.WorkflowId,
                identity.IcCountVariant, identity.MapVariant));
        if (row is null || !_policy.Value.Routes.Any(route => route.Identity == identity))
        {
            return Missing<bool>($"Routes[{identity.RouteId}].CanonicalPublication").Require();
        }
        if (identity.WorkflowId is ExperienceIds.GeneralMerge or ExperienceIds.GeneralReplace or ExperienceIds.CtrlRamReplace ||
            row.Publication.Selections.Length != 1)
        {
            return true;
        }
        IcCatalogSelectionDeclaration declaration = row.Publication.Selections[0];
        IcFileResult<IcRuleSelection> selected = IcRuleSelector.Select(catalog, identity.IcId,
            declaration.BindingId, declaration.Facts);
        return selected is not IcFileResult<IcRuleSelection>.Success success
            ? Missing<bool>($"Routes[{identity.RouteId}].ExactSelection").Require()
            : HasUndeclaredEnvelopeScope(row, success.Value)
            ? Missing<bool>($"Routes[{identity.RouteId}].CompilationContract.SourceEnvelopeScope").Require()
            : success.Value.Layout.SourceEnvelope is not null || success.Value.Contract is { Groups.IsEmpty: false };
    }

    private bool HasUndeclaredEnvelopeScope(IcPublishedRoute row, IcRuleSelection selection)
    {
        // A profile-wide envelope on another route cannot silently make this
        // layout static or dynamic. That scope needs an explicit declaration.
        return selection.Layout.SourceEnvelope is null && _catalog.Value.Require().PublishedRoutes.Any(other =>
            other.RouteId != row.RouteId && other.Profiles.Any(profile => row.Profiles.Any(current =>
                current.ProfileId == profile.ProfileId && current.ProfileVersion == profile.ProfileVersion)) &&
            other.Publication.Selections.Any(declaration => _catalog.Value.Require().Ics[declaration.SourcePath]
                .Layouts[declaration.LayoutId].SourceEnvelope is not null));
    }

    private static BuiltInFirmwareSourceResult<T>.Refused StaticProjectionFailure<T>(CapabilityRouteIdentity identity, IcFileError error)
    {
        return new(new BuiltInFirmwareSourceRefusal(error.Code == IcFileErrorCode.MissingFact
            ? BuiltInFirmwareSourceRefusalKind.MissingFact : BuiltInFirmwareSourceRefusalKind.ProjectionRejected,
            $"Routes[{identity.RouteId}].{error.Subject}", error));
    }
}
