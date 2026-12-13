using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.Composition;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPlanCompiler
{
    private const string RuntimeReferenceFirmwareVersionEditInvalid = "profile.v2.runtime-reference-replace.firmware-version-edit-invalid";
    internal const string RuntimeReferenceProcessorOrderInvalid = "profile.v2.runtime-reference-replace.processor-order-invalid";

    /// <summary>Lowers one catalog-prepared runtime reference Replace request through the shared plan algebra.</summary>
    internal static V2CompositionPlanCompileResult CompileRuntimeReferenceReplacePrepared(
        V2CompositionPreparationService.PreparedCompilation preparation,
        V2RuntimeReferenceReplaceCompileRequest request)
    {
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(request);
        TrustedCompositionProfileCatalogEntry profileEntry = preparation.ProfileEntry;
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap = preparation.ResolvedMap;
        IReadOnlyList<FirmwareMapFactBinding<FirmwareCapabilityFact>> capabilityAdmissions =
            preparation.CapabilityAdmissions;
        CompositionProfileDefinition profile = profileEntry.Profile;
        var issues = new List<CompositionIssue>();
        RuntimeReferenceReplaceProfileShape shape = AssertRuntimeReferenceReplaceProfileShape(profile);
        Dictionary<string, V2ExplicitMappingInputBinding> bindings =
            ValidateRuntimeReferenceReplaceBindings(shape, request, issues);
        if (issues.Count != 0)
        {
            return V2CompositionPlanCompileResult.Failed(issues);
        }

        V2ExplicitMappingInputBinding referenceBinding = bindings.Values.Single(binding =>
            StringComparer.Ordinal.Equals(binding.SlotId, shape.ReferenceSlot.SlotId));
        SourceEnvelopeExtent? sourceEnvelope = request.SourceEnvelope is { } envelope
            ? CreateRuntimeReferenceSourceEnvelope(shape, resolvedMap, envelope, referenceBinding, issues)
            : null;
        if (issues.Count != 0)
        {
            return V2CompositionPlanCompileResult.Failed(issues);
        }

        bool truncateCtrlRamSources =
            shape.SourceSlot.Normalization is CompiledTruncateCtrlRamInputNormalization;
        var spaces = bindings.Values.ToDictionary(
            static binding => binding.BindingId,
            binding => new AddressSpace(
                binding.BindingId,
                binding.ExactLengthBytes,
                AddressSpaceMutability.Immutable,
                inputOversizePolicy:
                    truncateCtrlRamSources && StringComparer.Ordinal.Equals(binding.SlotId, shape.SourceSlot.SlotId)
                        ? InputOversizePolicy.TruncateWithWarning
                        : InputOversizePolicy.Reject),
            StringComparer.Ordinal);
        spaces.Add(
            shape.Output.SpaceId,
            new AddressSpace(
                shape.Output.SpaceId,
                sourceEnvelope?.ActualOutputLength ?? resolvedMap.CapacityBytes,
                AddressSpaceMutability.Mutable));
        Dictionary<string, ResolvedView> views = LowerViews(profile, resolvedMap, spaces, issues);
        LoweredRegionAccess regionAccess = LowerRegionAccess(profile, resolvedMap, views, issues);
        bool touchesTp = ValidateRuntimeReferenceReplaceMappings(
            shape,
            resolvedMap.CapacityBytes,
            resolvedMap.ImageMap.Regions,
            request,
            bindings,
            regionAccess,
            issues);
        if (issues.Count != 0)
        {
            return V2CompositionPlanCompileResult.Failed(issues);
        }

        CompositionOperation[] mappingOperations = GeneralRuleLowering.LowerGeneralMappingOperations(request.Mappings);
        RuntimeFirmwareVersionEditLowering firmwareVersionEdit = LowerRuntimeFirmwareVersionEdit(
            shape.Output.SpaceId,
            shape.ReferenceSlot.SlotId,
            resolvedMap,
            truncateCtrlRamSources,
            shape.ProcessorOperation is not null,
            request.FirmwareVersionEdit,
            regionAccess.RegionsById,
            issues);
        CompositionOperationAdmission.ValidateOperationOverlaps([.. firmwareVersionEdit.Operations, .. mappingOperations], issues);
        if (issues.Count != 0)
        {
            return V2CompositionPlanCompileResult.Failed(issues);
        }

        CompositionOperation[] declaredProcessorOperations = LowerOperations(
            profile,
            resolvedMap,
            spaces,
            views,
            regionAccess,
            issues,
            useProcessorWriteAuthority: true);
        if (issues.Count != 0)
        {
            return V2CompositionPlanCompileResult.Failed(issues);
        }

        ValidatePostbuildPolicy(
            resolvedMap,
            truncateCtrlRamSources,
            request.PostbuildPolicy,
            bindings,
            mappingOperations,
            declaredProcessorOperations,
            issues);
        if (issues.Count != 0)
        {
            return V2CompositionPlanCompileResult.Failed(issues);
        }

        CompositionOperation[] processorOperations = touchesTp
            ? NarrowRuntimeReferenceProcessorAuthority(
                resolvedMap,
                truncateCtrlRamSources,
                mappingOperations,
                firmwareVersionEdit.PostbuildWriteRanges,
                request.PostbuildPolicy,
                request.PostbuildWriteRangeSections,
                request.ProcessorProtocolPlan,
                declaredProcessorOperations)
            : [];
        CompositionOperation[] operations = [.. firmwareVersionEdit.Operations, .. mappingOperations, .. processorOperations];

        var plan = new CompositionPlan(
            [ImageInitialization.Reference(
                shape.Output.SpaceId,
                referenceBinding.BindingId,
                sourceEnvelope?.ActualOutputLength ?? resolvedMap.CapacityBytes)],
            shape.Output.SpaceId,
            spaces.Values,
            operations);
        IReadOnlyList<CompiledValidationRequirement> versionValidations = CreateRuntimeFirmwareVersionValidations(request.FirmwareVersionEdit);
        IReadOnlyList<CompiledValidationRequirement> placementValidations =
            request.PostbuildPolicy is { } placement
                ?
                PostbuildPlacementRules.CreateRulePlacementValidations(placement, referenceBinding.BindingId)
                : [];
        IReadOnlyList<CompiledValidationRequirement> inputValidations = PostbuildPlacementRules.CreateRulePostbuildSourceValidations(request.PostbuildPolicy);
        string[] processorWriteViewIds = shape.ProcessorOperation is null
            ? []
            :
            [
                .. profile.ProcessorStages
                    .OfType<LegacyCombinerProfileProcessorStage>()
                    .Single(stage => StringComparer.Ordinal.Equals(
                        stage.ProcessorStageId,
                        shape.ProcessorOperation.ProcessorStageId))
                    .AllowedWriteViewIds,
            ];
        return Succeed(
            profile,
            preparation.BundleIdentity,
            profileEntry.EntryIdentity,
            new RuntimeReferenceReplaceV2CompilationContext(
                resolvedMap,
                profile.Header.AllowsConditionalProcessor,
                processorWriteViewIds,
                sourceEnvelope),
            plan,
            profile.InputSlots.Select(slot => MapInputSlot(slot, resolvedMap, sourceEnvelope: sourceEnvelope)),
            bindings.Values.Select(binding => new CompiledInputSpaceBinding(
                binding.BindingId,
                binding.SlotId,
                StringComparer.Ordinal.Equals(binding.SlotId, shape.ReferenceSlot.SlotId)
                    ? CompiledInputInstancePolicy.Singleton
                    : CompiledInputInstancePolicy.PerBinding)),
            regionAccess.Contract,
            capabilityAdmissions,
            runtimeExecutable: profile.Promotion.Stage == CompiledProfilePromotionStage.Supported,
            additionalValidationRequirements:
            [
                .. inputValidations,
                .. versionValidations,
                .. placementValidations,
            ]);
    }

    private static SourceEnvelopeExtent? CreateRuntimeReferenceSourceEnvelope(
        RuntimeReferenceReplaceProfileShape shape,
        FirmwareFamilyResolutionDefinition.ResolvedFirmwareImageMap resolvedMap,
        V2RuntimeReferenceReplaceSourceEnvelope envelope,
        V2ExplicitMappingInputBinding referenceBinding,
        List<CompositionIssue> issues)
    {
        string? rootRegionId = RuntimeReferenceReplaceV2CompilationContext.GetTilingTemplateRootRegionId(resolvedMap);
        if (rootRegionId is null || envelope.LayoutTemplateCapacity != resolvedMap.CapacityBytes ||
            !V2RuntimeReferenceAdmission.IsEnvelopeLengthValid(referenceBinding.ExactLengthBytes, resolvedMap.CapacityBytes))
        {
            issues.Add(RuntimeReferenceMappingAdmission.RuntimeReferenceSourceEnvelopeIssue(shape.ReferenceSlot.SlotId));
            return null;
        }

        return new SourceEnvelopeExtent(
            shape.ReferenceSlot.SlotId,
            rootRegionId,
            resolvedMap.ImageMap.MapId,
            resolvedMap.CapacityBytes,
            referenceBinding.ExactLengthBytes,
            envelope.ExpectedOuterLengths,
            envelope.UnexpectedLengthIssueCode);
    }

    internal static bool TryGetRuntimeReferenceReplaceSelectionShape(
        CompositionProfileDefinition profile,
        out string referenceSlotId,
        out bool allowsTopologyDisambiguation)
    {
        ArgumentNullException.ThrowIfNull(profile);
        referenceSlotId = string.Empty;
        allowsTopologyDisambiguation = false;
        if (profile.Header.CompilationContextKind != V2CompilationContextKind.RuntimeReferenceReplace)
        {
            return false;
        }

        RuntimeReferenceReplaceProfileShape shape = AssertRuntimeReferenceReplaceProfileShape(profile);
        referenceSlotId = shape.ReferenceSlot.SlotId;
        allowsTopologyDisambiguation =
            shape.SourceSlot.Normalization is CompiledTruncateCtrlRamInputNormalization;
        return true;
    }

    private static RuntimeReferenceReplaceProfileShape AssertRuntimeReferenceReplaceProfileShape(
        CompositionProfileDefinition profile)
    {
        MutableCompositionProfileSpace output = AssertOutputSpace(profile);
        var clone = (CloneProfileInitializer)output.Initializer;
        CompositionInputSlotDefinition reference = profile.InputSlots.Single(slot =>
            StringComparer.Ordinal.Equals(slot.SlotId, clone.SourceSlotId));
        CompositionInputSlotDefinition source = profile.InputSlots.Single(slot =>
            !StringComparer.Ordinal.Equals(slot.SlotId, clone.SourceSlotId));
        return new RuntimeReferenceReplaceProfileShape(
            reference,
            source,
            output,
            profile.Operations.SingleOrDefault(static operation =>
                operation.Kind == CompositionOperationKind.RunExternalProcessor));
    }

    internal static Dictionary<string, V2ExplicitMappingInputBinding> ValidateRuntimeReferenceReplaceBindings(
        RuntimeReferenceReplaceProfileShape shape,
        V2RuntimeReferenceReplaceCompileRequest request,
        List<CompositionIssue> issues)
    {
        return RuntimeReferenceMappingAdmission.ValidateRuntimeReferenceReplaceBindings(shape.ReferenceSlot.SlotId, shape.SourceSlot.SlotId,
            shape.Output.SpaceId, request, issues);
    }

    internal static bool ValidateRuntimeReferenceReplaceMappings(
        RuntimeReferenceReplaceProfileShape shape,
        long capacity,
        IReadOnlyList<FirmwareRegion> regions,
        V2RuntimeReferenceReplaceCompileRequest request,
        Dictionary<string, V2ExplicitMappingInputBinding> bindings,
        LoweredRegionAccess regionAccess,
        List<CompositionIssue> issues)
    {
        return RuntimeReferenceMappingAdmission.ValidateRuntimeReferenceReplaceMappings(shape.SourceSlot.SlotId, shape.Output.SpaceId,
            shape.SourceSlot.Normalization is CompiledTruncateCtrlRamInputNormalization,
            shape.ProcessorOperation?.OperationId, shape.ProcessorOperation?.Sequence ?? 0,
            capacity, regions, request, bindings, regionAccess, issues);
    }

    internal sealed record RuntimeReferenceReplaceProfileShape(
        CompositionInputSlotDefinition ReferenceSlot,
        CompositionInputSlotDefinition SourceSlot,
        MutableCompositionProfileSpace Output,
        CompositionOperationDefinition? ProcessorOperation);
}
