// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using NvtFwCombiner.Profiles.V2;

namespace NvtFwCombiner.Profiles.Composition;

internal static class PostbuildPlacementRules
{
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
}
