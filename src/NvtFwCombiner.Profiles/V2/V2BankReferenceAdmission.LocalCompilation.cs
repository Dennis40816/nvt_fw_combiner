// Copyright (c) 2026. All rights reserved.

using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Profiles.V2;

internal static partial class V2BankReferenceAdmission
{
    /// <summary>Checks the shared source bindings of the selected Perfect or Partial banks.</summary>
    internal static V2ExplicitMappingInputBinding[] RequireSharedBankSources(
        V2RuntimeReferenceBankReplaceRequest request, V2ExplicitMappingInputBinding[]? sharedSources)
    {
        V2ExplicitMappingInputBinding[] sources = [.. request.Replace.Bindings
            .Where(static binding => binding.SlotId != CompositionAddressSpaceIds.ReferenceBase)
            .OrderBy(static binding => binding.BindingId, StringComparer.Ordinal)];
        RequireBankShape(sharedSources is null || sources.Select(static item => (item.BindingId, item.SlotId, item.ExactLengthBytes))
            .SequenceEqual(sharedSources.Select(static item => (item.BindingId, item.SlotId, item.ExactLengthBytes))),
            "Selected banks must share the same source bindings.");
        return sources;
    }

    /// <summary>Retains the same supported validation obligations for both bank-local shapes.</summary>
    internal static void ValidateBankLocalValidations(IEnumerable<CompiledValidationRequirement> validations)
    {
        foreach (CompiledValidationRequirement validation in validations)
        {
            RequireBankShape(validation is CompiledUniformInputRangeValidation or CompiledFirmwareConfigBackupVersionValidation or
                CompiledFirmwareConfigBackupPlacementAuthorityValidation or CompiledFirmwareConfigBackupExpectedAddressValidation,
                "Unsupported bank-local validation obligation.");
        }
    }
}
