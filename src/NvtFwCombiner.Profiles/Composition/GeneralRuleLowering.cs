// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;
using NvtFwCombiner.Profiles.V2;
using static NvtFwCombiner.Profiles.V2.V2CompositionPlanCompiler;

namespace NvtFwCombiner.Profiles.Composition;

internal static class GeneralRuleLowering
{
    // A second declaration producer enters the existing General stages, without
    // fabricating a trusted bundle, resolved-map provenance or runtime admission.
    internal static CompositionPlan? LowerRuleLogicalOutput(
        string sourceSlotId, V2LogicalOutputCompileRequest request, List<CompositionIssue> issues)
    {
        ValidateLogicalRequest(sourceSlotId, CompositionAddressSpaceIds.OutputImage, request, issues);
        if (issues.Count != 0)
        {
            return null;
        }

        CompositionOperation[] operations = LowerGeneralMappingOperations(request.Mappings);
        CompositionOperationAdmission.ValidateOperationOverlaps(operations, issues);
        return issues.Count == 0
            ? new CompositionPlan(request.OutputInitializer.ToImageInitialization(CompositionAddressSpaceIds.OutputImage),
                [.. request.Bindings.Select(static binding => new AddressSpace(binding.BindingId,
                    binding.ExactLengthBytes, AddressSpaceMutability.Immutable)),
                 new AddressSpace(CompositionAddressSpaceIds.OutputImage, request.OutputInitializer.Capacity,
                    AddressSpaceMutability.Mutable)], operations)
            : null;
    }

    internal static CompositionPlan? LowerRuleReferenceReplace(
        string referenceSlotId, string sourceSlotId, long capacity,
        IReadOnlyList<FirmwareRegion> regions, CompiledRegionAccessContract access,
        V2RuntimeReferenceReplaceCompileRequest request, List<CompositionIssue> issues)
    {
        RuntimeReferenceReplaceProfileShape shape = new(
            RuleGeneralSlot(referenceSlotId, CompiledInputArtifactClass.ReferenceImage,
                CompiledInputSlotCardinality.ExactlyOne),
            RuleGeneralSlot(sourceSlotId, CompiledInputArtifactClass.Auxiliary,
                CompiledInputSlotCardinality.OneOrMore),
            new MutableCompositionProfileSpace(CompositionAddressSpaceIds.OutputImage,
                CompositionProfileSpaceKind.OutputImage, new FixedProfileCapacity(capacity),
                new CloneProfileInitializer(referenceSlotId)), null);
        Dictionary<string, V2ExplicitMappingInputBinding> bindings =
            ValidateRuntimeReferenceReplaceBindings(shape, request, issues);
        if (issues.Count != 0)
        {
            return null;
        }

        V2ExplicitMappingInputBinding reference = bindings.Values.First(binding => binding.SlotId == referenceSlotId);
        if (reference.ExactLengthBytes != capacity)
        {
            issues.Add(new CompositionIssue(RuntimeReferenceMappingAdmission.RuntimeReferenceBindingInvalid,
                "The reference binding must exactly match the declared output capacity."));
            return null;
        }

        LoweredRegionAccess regionAccess = new(access, new Dictionary<string, ResolvedRegionAccessRule>(StringComparer.Ordinal),
            regions.ToDictionary(static region => region.RegionId, StringComparer.Ordinal));
        _ = ValidateRuntimeReferenceReplaceMappings(shape, capacity, regions, request, bindings, regionAccess, issues);
        CompositionOperation[] operations = LowerGeneralMappingOperations(request.Mappings);
        CompositionOperationAdmission.ValidateOperationOverlaps(operations, issues);
        return issues.Count == 0
            ? new CompositionPlan(ImageInitialization.Reference(CompositionAddressSpaceIds.OutputImage,
                reference.BindingId, capacity),
                [.. request.Bindings.Select(static binding => new AddressSpace(binding.BindingId,
                    binding.ExactLengthBytes, AddressSpaceMutability.Immutable)),
                 new AddressSpace(CompositionAddressSpaceIds.OutputImage, capacity, AddressSpaceMutability.Mutable)],
                operations)
            : null;
    }

    internal static CompositionInputSlotDefinition RuleGeneralSlot(
        string slotId, CompiledInputArtifactClass artifactClass, CompiledInputSlotCardinality cardinality)
    {
        return new CompositionInputSlotDefinition(slotId, slotId, artifactClass, true, cardinality, [".bin"],
            artifactClass == CompiledInputArtifactClass.ReferenceImage
                ? new ResolvedMapCapacityInputLengthDefinition()
                : new CompiledBoundedInputLengthRequirement(1, int.MaxValue),
            new CompiledNoInputNormalization());
    }

    internal static CompositionOperation[] LowerGeneralMappingOperations(IEnumerable<ExplicitMapping> mappings)
    {
        return [.. mappings.Select(static mapping => mapping.OperationKind switch
        {
            ExplicitMappingOperationKind.CopyRange => CompositionOperation.CopyRange(mapping.MappingId,
                mapping.Sequence, mapping.SourceBindingId, mapping.SourceRange, mapping.TargetSpaceId,
                mapping.TargetRange, mapping.OverlapPolicy, mapping.Reason, mapping.Provenance),
            ExplicitMappingOperationKind.ReplaceRange => CompositionOperation.ReplaceRange(mapping.MappingId,
                mapping.Sequence, mapping.SourceBindingId, mapping.SourceRange, mapping.TargetSpaceId,
                mapping.TargetRange, mapping.OverlapPolicy, mapping.Reason, mapping.Provenance),
            _ => throw new ArgumentOutOfRangeException(nameof(mappings)),
        })];
    }
}
