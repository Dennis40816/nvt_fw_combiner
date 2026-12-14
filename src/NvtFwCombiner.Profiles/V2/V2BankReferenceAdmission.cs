// Copyright (c) 2026 Dennis Liu. All rights reserved.

using NvtFwCombiner.Domain.Composition;
using static NvtFwCombiner.Profiles.Composition.BankReferenceAdmission;

namespace NvtFwCombiner.Profiles.V2;

internal static class V2BankReferenceAdmission
{
    internal static void ValidateV2LocalBankPlan(CompositionPlan plan, long capacity,
        string message = "Bank-local compilation must retain the existing single Replace/postbuild contract.")
    {
        RequireBankShape(plan.Initializations.Count == 1, message);
        ValidateLocalBankPlan(plan, capacity, message);
        RequireBankShape(plan.OrderedOperations.All(static operation =>
            operation.Kind is CompositionOperationKind.ReplaceRange or CompositionOperationKind.PatchScalar or
                CompositionOperationKind.RunExternalProcessor), "Unsupported bank-local operation.");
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
