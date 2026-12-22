// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.Composition;

internal static class GeneralRuleLowering
{
    private const string LogicalBindingInvalid = "profile.v2.logical.binding-invalid";
    private const string LogicalMappingInvalid = "profile.v2.logical.mapping-invalid";
    private const string LogicalSourceOutOfBounds = "profile.v2.logical.source-out-of-bounds";
    private const string LogicalTargetOutOfBounds = "profile.v2.logical.target-out-of-bounds";
    // IC declarations enter the shared General plan algebra and runtime admission.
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

    internal static void ValidateLogicalRequest(
        string sourceSlotId,
        string outputSpaceId,
        V2LogicalOutputCompileRequest request,
        List<CompositionIssue> issues)
    {
        Dictionary<string, V2ExplicitMappingInputBinding> bindings = new Dictionary<string, V2ExplicitMappingInputBinding>(StringComparer.Ordinal);
        foreach (V2ExplicitMappingInputBinding? binding in request.Bindings)
        {
            if (binding is null ||
                string.IsNullOrWhiteSpace(binding.BindingId) ||
                !StringComparer.Ordinal.Equals(binding.SlotId, sourceSlotId) ||
                binding.ExactLengthBytes is <= 0 or > int.MaxValue ||
                StringComparer.Ordinal.Equals(binding.BindingId, outputSpaceId) ||
                !bindings.TryAdd(binding.BindingId, binding))
            {
                issues.Add(new CompositionIssue(
                    LogicalBindingInvalid,
                    "Logical-output bindings must be unique positive-length instances of the declared auxiliary slot."));
            }
        }

        if (bindings.Count == 0)
        {
            issues.Add(new CompositionIssue(
                LogicalBindingInvalid,
                "Logical-output compilation requires at least one concrete immutable input binding."));
        }

        HashSet<string> mappingIds = new HashSet<string>(StringComparer.Ordinal);
        HashSet<int> sequences = [];
        HashSet<string> referencedBindings = new HashSet<string>(StringComparer.Ordinal);
        foreach (ExplicitMapping? mapping in request.Mappings)
        {
            if (mapping is null ||
                !mappingIds.Add(mapping.MappingId) ||
                !sequences.Add(mapping.Sequence) ||
                mapping.OperationKind != ExplicitMappingOperationKind.CopyRange ||
                mapping.OverlapPolicy != OverlapPolicy.Reject ||
                !StringComparer.Ordinal.Equals(
                    mapping.TargetSpaceId,
                    CompositionAddressSpaceIds.OutputImage) ||
                mapping.TargetRegionId is not null ||
                mapping.SourceRange.Start % mapping.Alignment != 0 ||
                mapping.SourceRange.Length % mapping.Alignment != 0)
            {
                issues.Add(new CompositionIssue(
                    LogicalMappingInvalid,
                    "Logical-output mappings must be uniquely ordered aligned CopyRange writes to the logical output with reject overlap.",
                    mapping?.MappingId));
                continue;
            }

            if (!bindings.TryGetValue(mapping.SourceBindingId, out V2ExplicitMappingInputBinding? source))
            {
                issues.Add(new CompositionIssue(
                    LogicalMappingInvalid,
                    "Logical-output mapping names an unknown concrete source binding.",
                    mapping.MappingId));
                continue;
            }

            _ = referencedBindings.Add(source.BindingId);
            if (mapping.SourceRange.EndExclusive > source.ExactLengthBytes)
            {
                issues.Add(new CompositionIssue(
                    LogicalSourceOutOfBounds,
                    "Logical-output mapping source range escapes its concrete immutable binding.",
                    mapping.MappingId));
            }

            if (mapping.TargetRange.EndExclusive >
                request.OutputInitializer.Capacity)
            {
                issues.Add(new CompositionIssue(
                    LogicalTargetOutOfBounds,
                    "Logical-output mapping target range escapes the requested output capacity.",
                    mapping.MappingId));
            }
        }

        if (request.Mappings.Count == 0 || referencedBindings.Count != bindings.Count)
        {
            issues.Add(new CompositionIssue(
                LogicalMappingInvalid,
                "Logical-output compilation requires one or more mappings and every concrete input binding must be referenced.",
                "mappings"));
        }
    }
}
