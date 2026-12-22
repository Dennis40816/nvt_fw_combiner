using System.Text.Json;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Infrastructure.Composition;

/// <summary>Projects one admitted Saved Rule v2 document into its inspection result.</summary>
internal static partial class SavedRuleV2GeneralMergeDraftLoader
{
    internal static SavedRuleV2InspectionResult Load(
        JsonElement root,
        SavedRuleV2GeneralMergeAdmissionContext admissionContext)
    {
        ArgumentNullException.ThrowIfNull(admissionContext);
        SavedCompositionRuleV2AdmissionResult admission =
            SavedCompositionRuleV2Admission.ValidateGeneralMerge(
                root,
                admissionContext);
        return admission.IsValid
            ? ProjectMappings(root, admission.ParentBinding!, admission.Rule!)
            : Failed(admission.Issues);
    }

    private static SavedRuleV2InspectionResult ProjectMappings(
        JsonElement root,
        SavedRuleV2ParentBinding parentBinding,
        SavedRuleV2AdmittedGeneralMergeRule rule)
    {
        List<SavedRuleValidationIssue> issues = [];
        string ruleId = rule.RuleId;
        string ruleVersion = rule.RuleVersion;
        GeneralMappingDraftRow[] rows = ReadMappings(rule, issues);
        if (issues.Count != 0)
        {
            return Failed(issues);
        }

        try
        {
            return new SavedRuleV2InspectionResult(
                new SavedRuleExecutionIdentity(
                    ruleId,
                    ruleVersion,
                    SavedCompositionRuleV2ContentHasher.Calculate(root),
                    parentBinding),
                new GeneralMappingDraftState(rows),
                []);
        }
        catch (ArgumentException exception)
        {
            return Failed([Issue(
                SavedRuleIssueCodes.MappingRowInvalid,
                $"Saved Rule v2 cannot form one typed Customized Merge draft: {exception.Message}",
                "$.mappingFragments")]);
        }
    }

    private static GeneralMappingDraftRow[] ReadMappings(
        SavedRuleV2AdmittedGeneralMergeRule rule,
        List<SavedRuleValidationIssue> issues)
    {
        List<GeneralMappingDraftRow> rows = [];
        int index = 0;
        foreach ((JsonElement fragment, string sourceSlotId) in rule.Mappings)
        {
            string path = $"$.mappingFragments[{index++}]";
            TryAddMapping(
                fragment,
                path,
                sourceSlotId,
                rule.RuleId,
                rule.RuleVersion,
                rows,
                issues);
        }

        return [.. rows];
    }

    private static void TryAddMapping(
        JsonElement fragment,
        string path,
        string slotId,
        string ruleId,
        string ruleVersion,
        List<GeneralMappingDraftRow> rows,
        List<SavedRuleValidationIssue> issues)
    {
        string fragmentId = ReadRequiredString(
            fragment,
            "fragmentId",
            $"{path}.fragmentId",
            issues);
        string operationKind = ReadRequiredString(
            fragment,
            "operationKind",
            $"{path}.operationKind",
            issues);
        const string expectedOperationKind = SavedRuleSchemaTokens.OperationKindCopyRange;
        if (!StringComparer.Ordinal.Equals(
                operationKind,
                expectedOperationKind))
        {
            issues.Add(Issue(
                SavedRuleIssueCodes.OperationFragmentKindUnsupported,
                $"Customized Merge Saved Rule v2 mappings must use {expectedOperationKind}.",
                $"{path}.operationKind"));
        }

        string overlapPolicy = ReadRequiredString(
            fragment,
            "overlapPolicy",
            $"{path}.overlapPolicy",
            issues);
        if (!StringComparer.Ordinal.Equals(
                overlapPolicy,
                SavedRuleSchemaTokens.MappingOverlapReject))
        {
            issues.Add(Issue(
                SavedRuleIssueCodes.MappingRowOverlapPolicyUnsupported,
                "Customized Merge Saved Rule v2 mappings must reject overlap.",
                $"{path}.overlapPolicy"));
        }

        string targetRegionId = ReadRequiredString(
            fragment,
            "targetRegionId",
            $"{path}.targetRegionId",
            issues);
        if (!StringComparer.Ordinal.Equals(targetRegionId, GeneralMergeIds.OutputRegionId))
        {
            issues.Add(Issue(
                SavedRuleIssueCodes.MappingRowTargetRegionUnsupported,
                $"Current Customized Merge supports only target region '{GeneralMergeIds.OutputRegionId}'.",
                $"{path}.targetRegionId"));
        }

        if (!TryReadRange(
                fragment,
                "sourceRange",
                $"{path}.sourceRange",
                issues,
                out ByteRange sourceRange) ||
            !TryReadNonNegativeLong(
                fragment,
                "targetOffset",
                $"{path}.targetOffset",
                issues,
                out long targetOffset))
        {
            return;
        }

        ByteRange targetRange;
        try
        {
            targetRange = new ByteRange(targetOffset,
                sourceRange.Length);
        }
        catch (Exception exception) when (
            exception is ArgumentOutOfRangeException or OverflowException)
        {
            issues.Add(Issue(
                SavedRuleIssueCodes.RangeOverflow,
                $"Saved Rule v2 mapping '{fragmentId}' target range overflows.",
                $"{path}.targetOffset"));
            return;
        }

        string reason = ReadRequiredString(
            fragment,
            "reason",
            $"{path}.reason",
            issues);
        if (fragmentId.Length == 0 ||
            operationKind != expectedOperationKind ||
            overlapPolicy != SavedRuleSchemaTokens.MappingOverlapReject ||
            targetRegionId != GeneralMergeIds.OutputRegionId ||
            reason.Length == 0)
        {
            return;
        }

        try
        {
            rows.Add(new GeneralMappingDraftRow(
                fragmentId,
                ExplicitMappingOperationKind.CopyRange,
                GeneralMappingSource.File(slotId),
                sourceRange,
                CompositionAddressSpaceIds.OutputImage,
                targetRange,
                OverlapPolicy.Reject,
                alignment: 1,
                reason,
                GeneralMergeIds.OutputRegionId,
                OperationProvenance.SavedRule(ruleId, ruleVersion),
                GeneralMappingFileRangePreset.SourceSlice));
        }
        catch (ArgumentException exception)
        {
            issues.Add(Issue(
                SavedRuleIssueCodes.MappingRowInvalid,
                $"Saved Rule v2 mapping '{fragmentId}' is invalid: {exception.Message}",
                path));
        }
    }

}
