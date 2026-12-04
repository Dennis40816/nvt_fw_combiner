using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2CompositionPlanCompiler
{
    internal const string RuntimeReferenceBindingInvalid = "profile.v2.runtime-reference-replace.binding-invalid";
    internal const string RuntimeReferenceMappingInvalid = "profile.v2.runtime-reference-replace.mapping-invalid";
    private const string RuntimeReferenceSourceOutOfBounds = "profile.v2.runtime-reference-replace.source-out-of-bounds";
    private const string RuntimeReferenceTargetOutOfBounds = "profile.v2.runtime-reference-replace.target-out-of-bounds";
    private const string RuntimeReferenceCtrlRamTargetInvalid = "profile.v2.runtime-reference-replace.ctrlram-target-invalid";
    private const string RuntimeReferenceFirmwareVersionEditInvalid = "profile.v2.runtime-reference-replace.firmware-version-edit-invalid";
    private const string RuntimeReferenceProcessorRequired = "profile.v2.runtime-reference-replace.processor-required";
    internal const string RuntimeReferenceProcessorOrderInvalid = "profile.v2.runtime-reference-replace.processor-order-invalid";
    private const string RuntimeReferenceSourceEnvelopeInvalid = "profile.v2.runtime-reference-replace.source-envelope-invalid";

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

        CompositionOperation[] mappingOperations = NvtFwCombiner.Profiles.Composition.GeneralRuleLowering.LowerGeneralMappingOperations(request.Mappings);
        RuntimeFirmwareVersionEditLowering firmwareVersionEdit = LowerRuntimeFirmwareVersionEdit(
            shape.Output.SpaceId,
            shape.ReferenceSlot.SlotId,
            resolvedMap,
            truncateCtrlRamSources,
            shape.ProcessorOperation is not null,
            request.FirmwareVersionEdit,
            regionAccess.RegionsById,
            issues);
        ValidateOperationOverlaps([.. firmwareVersionEdit.Operations, .. mappingOperations], issues);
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
                NvtFwCombiner.Profiles.Composition.PostbuildPlacementRules.CreateRulePlacementValidations(placement, referenceBinding.BindingId)
                : [];
        IReadOnlyList<CompiledValidationRequirement> inputValidations = NvtFwCombiner.Profiles.Composition.PostbuildPlacementRules.CreateRulePostbuildSourceValidations(request.PostbuildPolicy);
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
            issues.Add(RuntimeReferenceSourceEnvelopeIssue(shape.ReferenceSlot.SlotId));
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

    internal static CompositionIssue RuntimeReferenceSourceEnvelopeIssue(string referenceSlotId)
    {
        return new CompositionIssue(RuntimeReferenceSourceEnvelopeInvalid,
            "A runtime reference envelope requires a longer reference over a canonical layout template tiled by its top-level regions.",
            referenceSlotId);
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
        return ValidateRuntimeReferenceReplaceBindings(shape.ReferenceSlot.SlotId, shape.SourceSlot.SlotId,
            shape.Output.SpaceId, request, issues);
    }

    internal static Dictionary<string, V2ExplicitMappingInputBinding> ValidateRuntimeReferenceReplaceBindings(
        string referenceSlotId, string sourceSlotId, string outputSpaceId,
        V2RuntimeReferenceReplaceCompileRequest request, List<CompositionIssue> issues)
    {
        Dictionary<string, V2ExplicitMappingInputBinding> bindings = new(StringComparer.Ordinal);
        int referenceCount = 0;
        int sourceCount = 0;
        foreach (V2ExplicitMappingInputBinding? binding in request.Bindings)
        {
            bool isReference = binding is not null && StringComparer.Ordinal.Equals(binding.SlotId, referenceSlotId);
            bool isSource = binding is not null && StringComparer.Ordinal.Equals(binding.SlotId, sourceSlotId);
            bool valid = binding is not null &&
                !string.IsNullOrWhiteSpace(binding.BindingId) &&
                !StringComparer.Ordinal.Equals(binding.BindingId, outputSpaceId) &&
                (isReference || isSource) &&
                binding.ExactLengthBytes > 0 &&
                (isReference || binding.ExactLengthBytes <= int.MaxValue) &&
                bindings.TryAdd(binding.BindingId, binding);
            if (!valid)
            {
                issues.Add(new CompositionIssue(
                    RuntimeReferenceBindingInvalid,
                    "Runtime reference-replace bindings must be unique declared reference or source instances with valid exact lengths."));
                continue;
            }

            referenceCount += isReference ? 1 : 0;
            sourceCount += isSource ? 1 : 0;
        }

        if (referenceCount != 1 || sourceCount == 0)
        {
            issues.Add(new CompositionIssue(
                RuntimeReferenceBindingInvalid,
                "Runtime reference-replace compilation requires exactly one map-capacity reference binding and one or more typed per-binding sources."));
        }

        return bindings;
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
        return ValidateRuntimeReferenceReplaceMappings(shape.SourceSlot.SlotId, shape.Output.SpaceId,
            shape.SourceSlot.Normalization is CompiledTruncateCtrlRamInputNormalization,
            shape.ProcessorOperation?.OperationId, shape.ProcessorOperation?.Sequence ?? 0,
            capacity, regions, request, bindings, regionAccess, issues);
    }

    internal static bool ValidateRuntimeReferenceReplaceMappings(
        string sourceSlotId, string outputSpaceId, bool restrictsTargetsToTpCtrlRam,
        string? processorId, System.Numerics.BigInteger processorSequence,
        long capacity, IReadOnlyList<FirmwareRegion> regions,
        V2RuntimeReferenceReplaceCompileRequest request,
        Dictionary<string, V2ExplicitMappingInputBinding> bindings,
        LoweredRegionAccess regionAccess, List<CompositionIssue> issues)
    {
        bool touchesTp = false;

        HashSet<string> mappingIds = new(StringComparer.Ordinal);
        HashSet<int> sequences = [];
        HashSet<string> referencedSourceBindingIds = new(StringComparer.Ordinal);
        foreach (ExplicitMapping? mapping in request.Mappings)
        {
            if (mapping is null ||
                !mappingIds.Add(mapping.MappingId) ||
                !sequences.Add(mapping.Sequence) ||
                mapping.OperationKind != ExplicitMappingOperationKind.ReplaceRange ||
                mapping.OverlapPolicy != OverlapPolicy.Reject ||
                !StringComparer.Ordinal.Equals(mapping.TargetSpaceId, outputSpaceId) ||
                mapping.TargetRegionId is not null ||
                mapping.Alignment != 1)
            {
                issues.Add(new CompositionIssue(
                    RuntimeReferenceMappingInvalid,
                    "Runtime reference-replace mappings must be uniquely ordered unaligned ReplaceRange writes to the output without caller-owned region authority.",
                    mapping?.MappingId));
                continue;
            }

            if (!bindings.TryGetValue(mapping.SourceBindingId, out V2ExplicitMappingInputBinding? source) ||
                !StringComparer.Ordinal.Equals(source.SlotId, sourceSlotId))
            {
                issues.Add(new CompositionIssue(
                    RuntimeReferenceMappingInvalid,
                    "Runtime reference-replace mappings must read one declared source binding, never the reference image.",
                    mapping.MappingId));
                continue;
            }

            _ = referencedSourceBindingIds.Add(source.BindingId);
            ValidateRuntimeReferenceReplaceSourceRange(mapping, source.ExactLengthBytes, issues);

            if (mapping.TargetRange.EndExclusive > capacity)
            {
                issues.Add(new CompositionIssue(
                    RuntimeReferenceTargetOutOfBounds,
                    "Runtime reference-replace mapping target range escapes the resolved physical image map.",
                    mapping.MappingId));
                continue;
            }

            if (!CompiledRegionAccessContract.TryResolveGoverningRegionChain(
                    mapping.TargetRange,
                    regionAccess.RegionsById,
                    out FirmwareRegion[] governingRegionChain))
            {
                issues.Add(new CompositionIssue(
                    RuntimeReferenceTargetOutOfBounds,
                    "Runtime reference-replace mapping target range is not contained by one canonical physical region chain.",
                    mapping.MappingId));
                continue;
            }

            FirmwareRegion governingRegion = governingRegionChain[^1];
            if (restrictsTargetsToTpCtrlRam &&
                (governingRegion.Owner != FirmwareRegionOwner.Tp ||
                 governingRegion.Kind != FirmwareRegionKind.CtrlRam))
            {
                issues.Add(new CompositionIssue(
                    RuntimeReferenceCtrlRamTargetInvalid,
                    "CtrlRAM Replace mappings must target one canonical TP-owned CtrlRAM region.",
                    mapping.MappingId));
                continue;
            }

            touchesTp |= regions.Any(region =>
                region.Owner == FirmwareRegionOwner.Tp &&
                region.Range.Overlaps(mapping.TargetRange));

            _ = TryAuthorizeTargetWrite(
                mapping.MappingId,
                "runtime-request-target",
                new ResolvedView(
                    outputSpaceId,
                    mapping.TargetRange,
                    governingRegionChain,
                    IsSourceOnly: false),
                regionAccess,
                issues);
        }

        int sourceBindingCount = bindings.Values.Count(binding =>
            StringComparer.Ordinal.Equals(binding.SlotId, sourceSlotId));
        V2RuntimeReferenceAdmission.ValidateMappingCoverage(request.Mappings.Count, referencedSourceBindingIds.Count, sourceBindingCount, issues);

        if (touchesTp && processorId is null)
        {
            issues.Add(new CompositionIssue(
                RuntimeReferenceProcessorRequired,
                "A runtime reference Replace mapping touches a TP-owned canonical region, but the selected profile has no approved Legacy Combiner refresh stage.",
                "mappings"));
        }
        else if (touchesTp && processorId is not null)
        {
            V2RuntimeReferenceAdmission.ValidateProcessorOrder(request.Mappings, processorSequence, processorId, issues);
        }

        return touchesTp;
    }

    internal sealed record RuntimeReferenceReplaceProfileShape(
        CompositionInputSlotDefinition ReferenceSlot,
        CompositionInputSlotDefinition SourceSlot,
        MutableCompositionProfileSpace Output,
        CompositionOperationDefinition? ProcessorOperation);
}
