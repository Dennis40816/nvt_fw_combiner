using System.Numerics;
// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Domain.Firmware;

namespace NvtFwCombiner.Profiles.Composition;

internal static class RuntimeReferenceMappingAdmission
{
    internal const string RuntimeReferenceBindingInvalid = "profile.v2.runtime-reference-replace.binding-invalid";
    internal const string RuntimeReferenceMappingInvalid = "profile.v2.runtime-reference-replace.mapping-invalid";
    private const string RuntimeReferenceTargetOutOfBounds = "profile.v2.runtime-reference-replace.target-out-of-bounds";
    private const string RuntimeReferenceCtrlRamTargetInvalid = "profile.v2.runtime-reference-replace.ctrlram-target-invalid";
    private const string RuntimeReferenceSourceEnvelopeInvalid = "profile.v2.runtime-reference-replace.source-envelope-invalid";

    internal static CompositionIssue RuntimeReferenceSourceEnvelopeIssue(string referenceSlotId)
    {
        return new CompositionIssue(RuntimeReferenceSourceEnvelopeInvalid,
            "A runtime reference envelope requires a longer reference over a canonical layout template tiled by its top-level regions.",
            referenceSlotId);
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
            RuntimeReferenceMappingAdmission.ValidateRuntimeReferenceReplaceSourceRange(mapping, source.ExactLengthBytes, issues);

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
                    "DP/CtrlRAM Replace mappings must target one canonical TP-owned CtrlRAM region.",
                    mapping.MappingId));
                continue;
            }

            touchesTp |= regions.Any(region =>
                region.Owner == FirmwareRegionOwner.Tp &&
                region.Range.Overlaps(mapping.TargetRange));

            _ = RegionWriteAuthority.TryAuthorizeTargetWrite(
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
        RuntimeReferenceMappingAdmission.ValidateMappingCoverage(request.Mappings.Count, referencedSourceBindingIds.Count, sourceBindingCount, issues);

        if (touchesTp && processorId is null)
        {
            issues.Add(new CompositionIssue(
                PostbuildPlacementRules.RuntimeReferenceProcessorRequired,
                "A runtime reference Replace mapping touches a TP-owned canonical region, but the selected profile has no approved Legacy Combiner refresh stage.",
                "mappings"));
        }
        else if (touchesTp && processorId is not null)
        {
            RuntimeReferenceMappingAdmission.ValidateProcessorOrder(request.Mappings, processorSequence, processorId, issues);
        }

        return touchesTp;
    }

    internal const string RuntimeReferenceProcessorOrderInvalid = "profile.v2.runtime-reference-replace.processor-order-invalid";

    private const string RuntimeReferenceSourceOutOfBounds = "profile.v2.runtime-reference-replace.source-out-of-bounds";

    internal static bool IsEnvelopeLengthValid(long referenceLength, long templateCapacity)
    {
        return referenceLength > templateCapacity;
    }

    internal static void ValidateMappingCoverage(
        int mappingCount, int referencedSourceCount, int sourceBindingCount, List<CompositionIssue> issues)
    {
        if (mappingCount == 0 || referencedSourceCount != sourceBindingCount)
        {
            issues.Add(new CompositionIssue(RuntimeReferenceMappingAdmission.RuntimeReferenceMappingInvalid,
                "Runtime reference-replace compilation requires mappings for every concrete auxiliary source binding.", "mappings"));
        }
    }

    internal static void ValidateProcessorOrder(
        IReadOnlyList<ExplicitMapping> mappings, BigInteger processorSequence, string processorId, List<CompositionIssue> issues)
    {
        if (mappings.Any(mapping => mapping is not null && mapping.Sequence >= processorSequence))
        {
            issues.Add(new CompositionIssue(RuntimeReferenceProcessorOrderInvalid,
                "Every runtime reference Replace mapping must run before the profile-owned Legacy Combiner refresh stage.", processorId));
        }
    }

    internal static void ValidateRuntimeReferenceReplaceSourceRange(
        ExplicitMapping mapping, long sourceLength, List<CompositionIssue> issues)
    {
        if (mapping.SourceRange.EndExclusive > sourceLength)
        {
            issues.Add(new CompositionIssue(RuntimeReferenceSourceOutOfBounds,
                "Runtime reference-replace mapping source range escapes its concrete immutable binding.", mapping.MappingId));
        }
    }
}
