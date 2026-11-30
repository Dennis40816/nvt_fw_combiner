// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Collections.Immutable;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Bootstrap.Tests.IcFiles;

internal static partial class NeutralPlanComparison
{
    // Validation IDs identify declarations, not behavior. Keep every behavioral
    // field, including input-load checks owned outside CompositionPlan.
    internal static ImmutableArray<PlanDifference> CompareValidations(
        IReadOnlyList<CompiledValidationRequirement> expected,
        IReadOnlyList<CompiledValidationRequirement> actual, string scope = "validations")
    {
        return CompareContractValues(ProjectValidations(expected, scope), ProjectValidations(actual, scope));
    }

    internal static ImmutableArray<NeutralValue> ProjectValidations(
        IReadOnlyList<CompiledValidationRequirement> requirements, string scope)
    {
        List<NeutralValue> values = [];
        CompiledValidationRequirement[] ordered = [.. requirements.OrderBy(ValidationSortKey, StringComparer.Ordinal)];
        values.Add(new NeutralValue(scope + ".count", Render(ordered.Length)));
        for (int index = 0; index < ordered.Length; index++)
        {
            ProjectValidation(ordered[index], $"{scope}[{index}]", values);
        }

        return [.. values];
    }

    private static string ValidationSortKey(CompiledValidationRequirement requirement)
    {
        List<NeutralValue> values = [];
        ProjectValidation(requirement, string.Empty, values);
        return string.Join("|", values.Select(static value => value.Path + "=" + value.Value));
    }

    private static void ProjectValidation(CompiledValidationRequirement requirement, string path, List<NeutralValue> values)
    {
        Add("kind", requirement.GetType().Name);
        Add("stage", requirement.Stage);
        Add("severity", requirement.Severity);
        Add("issueCode", requirement.IssueCode);
        switch (requirement)
        {
            case CompiledUniformInputRangeValidation uniform:
                Add("space", uniform.AddressSpaceId);
                Add("ranges.count", uniform.Ranges.Count);
                for (int index = 0; index < uniform.Ranges.Count; index++)
                {
                    Add($"ranges[{index}].start", uniform.Ranges[index].Start);
                    Add($"ranges[{index}].endExclusive", uniform.Ranges[index].EndExclusive);
                }
                break;
            case CompiledFirmwareConfigBackupPlacementAuthorityValidation authority:
                Add("space", authority.ReferenceAddressSpaceId);
                Add("range.start", authority.AuthorityRange.Start);
                Add("range.endExclusive", authority.AuthorityRange.EndExclusive);
                Add("backupLength", authority.BackupLength);
                Add("inactiveMutationIssueCode", authority.InactiveMutationIssueCode);
                break;
            case CompiledFirmwareConfigBackupExpectedAddressValidation address:
                Add("space", CompositionAddressSpaceIds.OutputImage);
                Add("expectedStart", address.ExpectedStart);
                break;
            case CompiledFirmwareConfigBackupVersionValidation version:
                Add("space", CompositionAddressSpaceIds.OutputImage);
                Add("invalidIssueCode", version.InvalidIssueCode);
                Add("firmwareVersion", version.FirmwareVersion);
                Add("firmwareSubVersion", version.FirmwareSubVersion);
                break;
            case CompiledBankScopedValidation bank:
                Add("bank", bank.Bank.BankId);
                ProjectValidation(bank.Local, path + ".local", values);
                break;
            default:
                ProjectMetadataValidation(requirement, path, values);
                break;
        }

        void Add<T>(string field, T value)
        {
            values.Add(new NeutralValue(path + "." + field, Render(value)));
        }
    }

    private static void ProjectMetadataValidation(CompiledValidationRequirement requirement, string path, List<NeutralValue> values)
    {
        switch (requirement)
        {
            case CompiledMetadataValueValidation metadata:
                Add("field.binding", metadata.Field.BindingId);
                Add("field.id", metadata.Field.FieldId);
                Add("comparison", metadata.Comparison);
                Add("expectedValues.count", metadata.ExpectedValues.Count);
                for (int index = 0; index < metadata.ExpectedValues.Count; index++)
                {
                    Add($"expectedValues[{index}]", metadata.ExpectedValues[index]);
                }
                break;
            case CompiledPidSanityValidation pid:
                Add("field.binding", pid.Field.BindingId);
                Add("field.id", pid.Field.FieldId);
                break;
            case CompiledMetadataEqualityValidation equality:
                Add("left.binding", equality.Left.BindingId);
                Add("left.id", equality.Left.FieldId);
                Add("right.binding", equality.Right.BindingId);
                Add("right.id", equality.Right.FieldId);
                break;
            case CompiledRejectMetadataBytePatternValidation pattern:
                Add("field.binding", pattern.Field.BindingId);
                Add("field.id", pattern.Field.FieldId);
                Add("rejectedPatterns", string.Join(",", pattern.RejectedPatterns));
                break;
            case CompiledViewByteAssertionValidation assertion:
                Add("viewId", assertion.ViewId);
                Add("expected", assertion.Expected.Hex);
                Add("mask", assertion.Mask?.Hex);
                break;
            default:
                throw new InvalidDataException("Unprojected validation kind: " + requirement.GetType().Name);
        }

        void Add<T>(string field, T value)
        {
            values.Add(new NeutralValue(path + "." + field, Render(value)));
        }
    }
}
