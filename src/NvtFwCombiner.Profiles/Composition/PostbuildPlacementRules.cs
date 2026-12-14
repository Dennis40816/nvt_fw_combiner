// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.Composition;

internal static class PostbuildPlacementRules
{
    internal const string RuntimeReferenceProcessorRequired = "profile.v2.runtime-reference-replace.processor-required";

    // Both declaration compilers use this owner before authority narrowing.
    // It admits an already count-resolved host policy; it never locates bytes.
    internal static bool IsRulePostbuildPolicyValid(
        V2RuntimeReferenceReplacePostbuildPolicy policy,
        bool truncatesCtrlRamSources,
        int? chipCount,
        long capacity,
        IReadOnlyDictionary<string, long> inputLengths,
        IReadOnlyList<CompositionOperation> mappings,
        IReadOnlyList<CompositionOperation> processors,
        ByteRange? declaredPlacementAuthority = null)
    {
        bool sourceValidationIsValid = policy.SourceAddressSpaceId is null ||
            (inputLengths.TryGetValue(policy.SourceAddressSpaceId, out long sourceLength) &&
             policy.RequiredNonuniformSourceRanges.All(range => range.EndExclusive <= sourceLength &&
                 mappings.Any(mapping => mapping.SourceSpaceId == policy.SourceAddressSpaceId && mapping.SourceRange == range)));
        ByteRange authority = declaredPlacementAuthority ?? policy.DeclaredProcessorAuthority;
        return sourceValidationIsValid && truncatesCtrlRamSources && chipCount is >= 2 &&
            policy.DeclaredProcessorAuthority.Contains(authority) && authority.Contains(policy.ResolvedProcessorAuthority) &&
            capacity >= policy.DeclaredProcessorAuthority.EndExclusive &&
            mappings.All(mapping => !mapping.TargetRange.Overlaps(policy.ResolvedProcessorAuthority)) &&
            processors is [CompositionOperation processor] &&
            authority.Subtract(processor.ExternalProcessorInvocation!.AllowedWriteRanges).Count == 0;
    }

    internal static CompiledValidationRequirement[] CreateRulePlacementValidations(
        V2RuntimeReferenceReplacePostbuildPolicy policy, string referenceBindingId)
    {
        return
        [
            CompiledValidationRequirements.FirmwareConfigBackupPlacementAuthority(
                "verify-nvt-fwconfig-backup-authority", policy.InvalidPlacementIssueCode,
                policy.InactiveMutationIssueCode, referenceBindingId,
                policy.ResolvedProcessorAuthority, policy.FirmwareConfigBackupLength),
            CompiledValidationRequirements.FirmwareConfigBackupExpectedAddress(
                "verify-nvt-fwconfig-backup-expected-address", policy.UnexpectedPlacementIssueCode,
                policy.ExpectedFirmwareConfigBackupStart),
        ];
    }

    internal static CompiledValidationRequirement[] CreateRulePostbuildSourceValidations(
        V2RuntimeReferenceReplacePostbuildPolicy? policy)
    {
        return policy is { SourceAddressSpaceId: { } source, UniformSourceIssueCode: { } issue }
            ? [CompiledValidationRequirements.RejectUniformInputRanges(
                "verify-dynamic-diffdlm-active-source-records", CompiledValidationSeverity.Error,
                issue, source, policy.RequiredNonuniformSourceRanges)]
            : [];
    }

    // Shared by profile and structure C binding. The range subtraction and
    // mapping-based authority narrowing retain one semantic owner.
    internal static CompositionOperation[] NarrowRuleProcessorAuthority(
        IReadOnlyList<ByteRange> canonicalCtrlRamRanges,
        IReadOnlyList<CompositionOperation> mappingOperations,
        IReadOnlyList<ByteRange> postbuildFirmwareVersionWrites,
        V2RuntimeReferenceReplacePostbuildPolicy? postbuildPolicy,
        IReadOnlyList<ExternalProcessorWriteRangeSection> postbuildWriteRangeSections,
        ExternalProcessorProtocolPlan? processorProtocolPlan,
        CompositionOperation[] processorOperations)
    {
        CompositionOperation processor = processorOperations is [CompositionOperation only]
            ? only : throw new ArgumentException("Authority narrowing requires one processor operation.", nameof(processorOperations));
        ExternalProcessorInvocation declared = processor.ExternalProcessorInvocation!;
        List<ByteRange> allowedWrites = [];
        foreach (ByteRange declaredRange in declared.AllowedWriteRanges)
        {
            IReadOnlyList<ByteRange> nonCtrlRam = [declaredRange];
            foreach (ByteRange ctrlRamRange in canonicalCtrlRamRanges)
            {
                nonCtrlRam =
                [
                    .. nonCtrlRam.SelectMany(range => range.Subtract([ctrlRamRange])),
                ];
            }

            allowedWrites.AddRange(nonCtrlRam);
            allowedWrites.AddRange(mappingOperations
                .Select(mapping => mapping.TargetRange.Intersect(declaredRange))
                .Where(static overlap => overlap is not null)
                .Select(static overlap => overlap!.Value));
        }

        allowedWrites.AddRange(postbuildFirmwareVersionWrites);
        if (postbuildPolicy is not null)
        {
            allowedWrites =
            [
                .. allowedWrites.SelectMany(range =>
                    range.Subtract([postbuildPolicy.ResolvedProcessorAuthority])),
            ];
            allowedWrites.Add(postbuildPolicy.ResolvedProcessorAuthority);
        }

        ExternalProcessorInvocation invocation = new(
            declared.ProcessorId,
            declared.ToolBindingId,
            declared.AllowedReadRanges,
            allowedWrites,
            declared.StagedSourceBindings,
            declared.AllowedWriteRangeSections
                .Concat(postbuildWriteRangeSections)
                .Where(section =>
                    allowedWrites.Any(range => range.Contains(section.Range)))
                .DistinctBy(section => (section.SectionId, section.Range, section.SourceRange)),
            declared.StagedArtifactBindings,
            declared.OutputAssertions,
            processorProtocolPlan ?? declared.ProtocolPlan);
        return
        [
            CompositionOperation.RunExternalProcessor(
                processor.OperationId,
                processor.Sequence,
                processor.TargetSpaceId,
                processor.TargetRange,
                invocation,
                processor.OverlapPolicy,
                processor.Reason,
                processor.Provenance),
        ];
    }

    // Both declaration compilers retain V2's typed postbuild refusal before authority narrowing.
    internal static void ValidateRulePostbuildPolicy(
        long capacity,
        int? chipCount,
        bool truncatesCtrlRamSources,
        V2RuntimeReferenceReplacePostbuildPolicy? postbuildPolicy,
        IReadOnlyDictionary<string, long> inputLengths,
        IReadOnlyList<CompositionOperation> mappingOperations,
        IReadOnlyList<CompositionOperation> processorOperations,
        List<CompositionIssue> issues)
    {
        if (postbuildPolicy is null)
        {
            return;
        }

        bool validShape = NvtFwCombiner.Profiles.Composition.PostbuildPlacementRules.IsRulePostbuildPolicyValid(postbuildPolicy, truncatesCtrlRamSources,
            chipCount, capacity, inputLengths,
            mappingOperations, processorOperations);
        if (!validShape)
        {
            issues.Add(new CompositionIssue(
                RuntimeReferenceProcessorRequired,
                $"Postbuild policy '{postbuildPolicy.PolicyId}' has stale, overlapping, or undeclared processor authority.",
                postbuildPolicy.PolicyId));
        }
    }
}
