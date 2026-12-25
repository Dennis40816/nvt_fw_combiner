// Resource bags intentionally expose many concise bindable labels; XML comments on each label add noise.
#pragma warning disable CS1591

using System.Globalization;
using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;
using NvtFwCombiner.Application.InputInspection;
using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Application.Metadata;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal readonly record struct MergeCard(string Label, string Description, FirmwareSlotKind Kind)
{
    internal string Title => Label + " BIN";

    internal FirmwareSlotViewModel Create(string slotId, string addressSpaceId, bool isOptional)
    {
        return new FirmwareSlotViewModel(slotId, Title, Description, Kind, isOptional, addressSpaceId: addressSpaceId);
    }
}

internal sealed partial class ShellTextResources
{
    // Still used by the output layout and report Hex Diff range views.
    internal string SelectLanguage(string english, string traditionalChinese)
    {
        return UseOriginalEnglishText ? english : traditionalChinese;
    }

    public string GetCtrlRamBaseBankRangeLabel(string bank)
    {
        return Format("CtrlRamBaseBankRangeLabel", bank);
    }

    public string GetCtrlRamBaseReferenceRangeValue(string range)
    {
        return Format("CtrlRamBaseReferenceRangeValue", range);
    }

    public string FormatDiffDlmPreservationSummary(int count)
    {
        return Format("DiffDlmPreservationSummary", count);
    }

    public string FormatEntireDiffDlmSummary()
    {
        return Get("EntireDiffDlmSummary");
    }

    public string FormatDiffDlmDetailsLabel()
    {
        return Get("DiffDlmDetailsLabel");
    }

    public string FormatDiffDlmIcLabel(int zeroBasedBlock)
    {
        return Format("DiffDlmIcLabel", zeroBasedBlock + 1);
    }

    public string FormatDiffDlmBlockLabel(int zeroBasedBlock)
    {
        return Format("DiffDlmBlockLabel", zeroBasedBlock);
    }

    public string FormatDiffDlmArtifactRangeLabel(string sourceSpaceId, string range)
    {
        return Format("DiffDlmArtifactRangeLabel", sourceSpaceId, range);
    }

    public string FormatDiffDlmFlashRangeLabel(string range)
    {
        return Format("DiffDlmFlashRangeLabel", range);
    }

    public string FormatDiffDlmKeptDisposition()
    {
        return Get("DiffDlmKeptDisposition");
    }

    public string GetReplaceModeDescription(string mode)
    {
        return mode switch
        {
            ExperienceIds.CtrlRamReplace => Get("CtrlRamReplaceDescription"),
            _ => Get("SelectReplaceMode"),
        };
    }

    public string GetReplaceBaseTitle(string mode)
    {
        // Every replace mode shares one base title; callers still pass the mode.
        _ = mode;
        return Get("ReplaceBaseTitle");
    }

    public static string GetReplaceBaseSubtitle(string mode)
    {
        return mode == ExperienceIds.CtrlRamReplace ? "FlashCode / TP FW" : string.Empty;
    }

    public string GetReplaceBaseDescription(string mode)
    {
        return mode switch
        {
            ExperienceIds.CtrlRamReplace => Get("CtrlRamBaseDescription"),
            _ => Get("ReplaceBaseDescription"),
        };
    }

    public (string Title, string Description) GetReplaceInputText(
        string? addressSpaceId,
        ReplaceInputRole inputRole,
        ReplaceRegionGroup regionGroup,
        string declaredTitle,
        string declaredDescription,
        CtrlRamInputDescriptionFacts? ctrlRamDescriptionFacts)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(declaredTitle);
        ArgumentException.ThrowIfNullOrWhiteSpace(declaredDescription);
        return inputRole switch
        {
            ReplaceInputRole.Dp => addressSpaceId switch
            {
                CompositionAddressSpaceIds.InitialCodeReplacement => (
                    Get("InitialCodeReplacementTitle"),
                    Get("InitialCodeReplacementDetail")),
                CompositionAddressSpaceIds.LdcReplacement => (
                    Get("LdcReplacementTitle"),
                    Get("LdcReplacementDetail")),
                CompositionAddressSpaceIds.DpReplacement => (
                    DpReplacementBinTitle,
                    Get("DpReplacementDetail")),
                _ => (declaredTitle, declaredDescription),
            },
            ReplaceInputRole.CtrlRam => (
                GetCtrlRamInputTitle(declaredTitle, regionGroup, ctrlRamDescriptionFacts),
                GetCtrlRamInputDescription(declaredDescription, ctrlRamDescriptionFacts)),
            ReplaceInputRole.None => (declaredTitle, declaredDescription),
            _ => throw new ArgumentOutOfRangeException(nameof(inputRole), inputRole, null),
        };
    }

    public string GetWorkflowEvidenceLabel(CapabilityWorkflowReadiness readiness)
    {
        ArgumentNullException.ThrowIfNull(readiness);
        return !readiness.IsAvailable
            ? Get("WorkflowUnavailable")
            : readiness.HasReviewedEvidence
            ? Get("WorkflowGoldenVerified")
            : VerificationText.Unverified(this);
    }

    public string GetWorkflowEvidenceTooltip(CapabilityWorkflowReadiness readiness)
    {
        ArgumentNullException.ThrowIfNull(readiness);
        return Format("WorkflowEvidenceTooltip", readiness.Reason, readiness.OpenCondition);
    }

    public string GetIcFamilyLabel(CapabilityFamilyRelationship relationship)
    {
        return relationship switch
        {
            CapabilityFamilyRelationship.PerfectAlias => Get("PerfectIcFamily"),
            CapabilityFamilyRelationship.PartialAlias => Get("PartialIcFamily"),
            CapabilityFamilyRelationship.Standalone => string.Empty,
            _ => throw new ArgumentOutOfRangeException(nameof(relationship), relationship, null),
        };
    }

    public string GetIcFamilyTooltip(CapabilityFamilySummary family)
    {
        ArgumentNullException.ThrowIfNull(family);
        return family.FamilyId is null
            ? string.Empty
            : Format("IcFamilyTooltip", family.FamilyId, family.Scope);
    }

    internal MergeCard MergeDpCard => new("DP", MergeDpSlotDescription, FirmwareSlotKind.Dp);
    internal MergeCard MergeTpCard => new("TP", MergeTpSlotDescription, FirmwareSlotKind.Tp);
    internal MergeCard MergeLdcCard => new("LDC", MergeLdcSlotDescription, FirmwareSlotKind.Dp);

    private const string AbDpLabel = "DP_AB";
    private const string AbTpALabel = "TPA";
    private const string AbTpBLabel = "TPB";

    internal MergeCard GetAbCard(CompiledAuthoringInputBinding input)
    {
        ArgumentNullException.ThrowIfNull(input);
        return input.Role switch
        {
            "ldc" => MergeLdcCard,
            "dp-ab" => new(AbDpLabel, Description("AbDpSlot", "AbDpSlotSize"), FirmwareSlotKind.Dp),
            "tp-a" => new(AbTpALabel, Description("AbTpASlot", "AbTpASlotSize"), FirmwareSlotKind.Tp),
            "tp-b" => new(AbTpBLabel, Description("AbTpBSlot", "AbTpBSlotSize"), FirmwareSlotKind.Tp),
            _ => throw new InvalidOperationException($"Unknown AB input role '{input.Role}'."),
        };

        string Description(string pendingKey, string sizeKey)
        {
            return input.RequiredEndExclusive is { } size ? Format(sizeKey, FormatInputLength(size)) : Get(pendingKey);
        }
    }

    public static string GetAbVersionLabel(CompiledInputVersionKind kind)
    {
        return kind switch
        {
            CompiledInputVersionKind.DpA => "DP1",
            CompiledInputVersionKind.DpB => "DP2",
            CompiledInputVersionKind.TpA => Neutral.Get("AbVersionTpA"),
            CompiledInputVersionKind.TpB => Neutral.Get("AbVersionTpB"),
            CompiledInputVersionKind.TpReferenceFirmwareConfig =>
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };
    }

    internal string AbUnknownVersionWarning => Get(nameof(AbUnknownVersionWarning));

    public string GetInputSlotInspectionStatus(AuthoringInputSlotStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        return status.InspectionLifecycle switch
        {
            AuthoringSlotLifecycle.Error when status.InspectionIssueCode?.StartsWith("composition.script.", StringComparison.Ordinal) != true &&
                GetInputIssueHelp(status.InspectionIssueCode ?? string.Empty,
                "error", status.Inspection?.DiagnosticEvidence, status.Inspection) is { } help => help.Title,
            AuthoringSlotLifecycle.Error when status.FileStamp is null => Get("InputUnreadable"),
            AuthoringSlotLifecycle.Error => Get("InputIncompatible"),
            AuthoringSlotLifecycle.Warning when StringComparer.Ordinal.Equals(
                status.InspectionIssueCode,
                InputArtifactInspectionIssueCodes.AbVersionMetadataUnknown) => AbUnknownVersionWarning,
            AuthoringSlotLifecycle.Warning when GetInputIssueHelp(status.InspectionIssueCode ?? string.Empty,
                "warning", status.Inspection?.DiagnosticEvidence, status.Inspection) is { } help =>
                help.Title,
            AuthoringSlotLifecycle.Warning => Get("InputHasWarning"),
            AuthoringSlotLifecycle.Verified => Get("InputReady"),
            AuthoringSlotLifecycle.Empty or AuthoringSlotLifecycle.Selected or
            AuthoringSlotLifecycle.Checking or null => throw new ArgumentException(
                "Only terminal slot health can be displayed.", nameof(status)),
            _ => throw new ArgumentOutOfRangeException(nameof(status)),
        };
    }

    public string GetAbMergeReadinessStatus(
        string ic, bool supported, int selectedCount,
        int requiredCount, long blockingCount, int warningCount,
        bool requiresDp = true)
    {
        string selected = Format("AbSelectionCount", selectedCount, requiredCount);
        return !supported ? Get("AbUnavailable") + Environment.NewLine + ic
            : blockingCount > 0 ? Get("AbInputBlocked") + Environment.NewLine +
                Format("AbErrorCount", blockingCount) + selected
            : selectedCount < requiredCount ? Get("AbInputsMissing") + Environment.NewLine +
                selected + " · " + (requiresDp ? AbDpLabel + ", " : string.Empty) + AbTpALabel + ", " + AbTpBLabel
            : warningCount > 0 ? Get("AbInputWarnings") + Environment.NewLine +
                Format("WarningCount", warningCount)
            : Get("AbReady");
    }

    public string GetIcDetailFamilyValue(CapabilityFamilySummary family)
    {
        ArgumentNullException.ThrowIfNull(family);
        return family.FamilyId is null
            ? Get("StandaloneIc")
            : $"{family.FamilyId} · {GetIcFamilyLabel(family.Relationship)}";
    }

    public string GetIcDetailReuseValue(CapabilityFamilySummary family)
    {
        ArgumentNullException.ThrowIfNull(family);
        return string.IsNullOrWhiteSpace(family.Scope)
            ? Get("NoIcReuse")
            : family.Scope;
    }

    public string GetIcDetailRuntimeValue(
        bool standardMerge,
        bool abMerge,
        bool ctrlRamReplace)
    {
        List<string> workflows = [];
        Add("Standard", standardMerge);
        Add("AB", abMerge);
        Add("DP/CtrlRAM", ctrlRamReplace);
        return workflows.Count == 0
            ? Get("NoExecutableWorkflow")
            : string.Join(" · ", workflows);

        void Add(string label, bool available)
        {
            if (available)
            {
                workflows.Add(label);
            }
        }
    }

    public string GetIcDetailEvidenceValue(
        CapabilityWorkflowReadiness ctrlRam)
    {
        ArgumentNullException.ThrowIfNull(ctrlRam);
        return !ctrlRam.IsAvailable
            ? Get("CtrlRamUnavailable")
            : ctrlRam.HasReviewedEvidence
                ? Get("CtrlRamVerified")
                : Format("CtrlRamUnverified", VerificationText.Unverified(this));
    }

    public string GetIcDetailSupportValue(bool abMerge)
    {
        return abMerge
            ? Get("AbSupportDetail")
            : Get("IcSupportDetail");
    }

    internal static string FormatByteCount(long byteCount, string format = "0.0")
    {
        const double kib = 1024;
        const double mib = 1024 * kib;
        return byteCount >= mib
            ? $"{(byteCount / mib).ToString(format, CultureInfo.InvariantCulture)} MB"
            : byteCount >= kib
                ? $"{(byteCount / kib).ToString(format, CultureInfo.InvariantCulture)} KB"
                : $"{byteCount.ToString(CultureInfo.InvariantCulture)} B";
    }

    private string FormatInputLength(long bytes)
    {
        // A no-break space keeps the number on the same line as its unit.
        return bytes > 0 && bytes % 1024 == 0
            ? FormattableString.Invariant($"{bytes / 1024}\u00a0KiB")
            : FormattableString.Invariant(
                $"{bytes}\u00a0{(bytes == 1 && UseOriginalEnglishText ? "byte" : Get("InputIssueBytesUnit"))}");
    }

    public string GetReplaceMemorySummary(string mode)
    {
        return mode switch
        {
            ExperienceIds.CtrlRamReplace => Get("CtrlRamMemorySummary"),
            _ => Get("SelectReplaceModeForMemory"),
        };
    }

    public string GetReplaceReadinessStatus(string mode, bool canRun, string icId)
    {
        return mode switch
        {
            ExperienceIds.CtrlRamReplace when canRun => Get("CtrlRamReady"),
            ExperienceIds.CtrlRamReplace => Format("CtrlRamNotReady", icId, WorkflowModeDisplayConverters.GetDisplayName(mode)),
            _ => Get("ReplaceModeMissing"),
        };
    }

    public string GetDpInputSelectionReadinessLabel(
        InputSelectionMemberReadiness member)
    {
        return member.Readiness switch
        {
            ResolvedChildReadiness.Ready => Get("InputApplicable"),
            ResolvedChildReadiness.PendingInput when member.NextAction is
            { Kind: InputSelectionNextActionKind.LoadArtifactFirst } nextAction =>
                PrerequisiteReasonText.ForSelection(this, nextAction.PrerequisiteReason,
                    GetInputArtifactRoleLabel(nextAction.SubjectId))?.Label ?? Format("WaitingForInput", GetInputArtifactRoleLabel(nextAction.SubjectId)),
            ResolvedChildReadiness.PendingInput => Get("WaitingForRequiredInput"),
            ResolvedChildReadiness.NotApplicable => Get("NotApplicableLabel"),
            ResolvedChildReadiness.Blocked => Get("InputBlocked"),
            _ => throw new ArgumentOutOfRangeException(nameof(member), member.Readiness, null),
        };
    }

    public string GetDpInputSelectionReadinessDetail(
        InputSelectionMemberReadiness member)
    {
        ArgumentNullException.ThrowIfNull(member);
        string reason = EnsureSentence(
            member.Reason,
            Get("InputUnresolved"));
        return member.Readiness switch
        {
            ResolvedChildReadiness.Ready => Get("InputReferenceReady"),
            ResolvedChildReadiness.PendingInput
                when member.NextAction?.Kind ==
                    InputSelectionNextActionKind.LoadArtifactFirst =>
                PrerequisiteReasonText.ForSelection(this, member.NextAction.PrerequisiteReason,
                    GetInputArtifactRoleLabel(member.NextAction.SubjectId))?.Detail ?? Format("LoadPrerequisiteFirst", GetInputArtifactRoleLabel(member.NextAction.SubjectId), reason),
            ResolvedChildReadiness.PendingInput => Format("InputPendingDetail", reason),
            ResolvedChildReadiness.NotApplicable => Format("InputNotApplicableDetail", reason),
            ResolvedChildReadiness.Blocked => Get("InputBlockedReason"),
            _ => throw new ArgumentOutOfRangeException(
                nameof(member),
                member.Readiness,
                null),
        };
    }

    public string GetStandardMergeInputSelectionReadinessDetail(
        InputSelectionMemberReadiness member)
    {
        ArgumentNullException.ThrowIfNull(member);
        return member.Readiness == ResolvedChildReadiness.Ready
            ? Get("StandardMergeInputReady")
            : GetDpInputSelectionReadinessDetail(member);
    }

    private static string GetInputArtifactRoleLabel(string artifactId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(artifactId);
        return MemoryLayoutProjector.GetArtifactKind(artifactId) switch
        {
            MemoryArtifactKind.Reference => "Reference FlashCode",
            MemoryArtifactKind.Dp => "DP BIN",
            MemoryArtifactKind.Tp => "TP BIN",
            MemoryArtifactKind.Other or MemoryArtifactKind.DpReplacement or MemoryArtifactKind.Ldc or MemoryArtifactKind.LdcReplacement or
                MemoryArtifactKind.DpAb or MemoryArtifactKind.TpA or MemoryArtifactKind.TpB or MemoryArtifactKind.TpBWork => artifactId,
            _ => throw new ArgumentOutOfRangeException(nameof(artifactId)),
        };
    }

    private static string EnsureSentence(string? value, string fallback)
    {
        string sentence = string.IsNullOrWhiteSpace(value)
            ? fallback
            : value.Trim();
        return sentence[^1] is '.' or '!' or '?' or '。' or '！' or '？'
            ? sentence
            : $"{sentence}.";
    }

    public string GetInputSelectionReadinessAutomationText(
        string label,
        string detail)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentException.ThrowIfNullOrWhiteSpace(detail);
        return Format("InputReadinessAccessible", label, detail);
    }

    public string GetMergeMemorySummary(string mode, bool isStandardMergeSupported, bool hasGeneralMapping)
    {
        return mode switch
        {
            ExperienceIds.StandardMerge when isStandardMergeSupported => Get("StandardMergeMemorySummary"),
            ExperienceIds.StandardMerge => Get("MergeProfileMissing"),
            ExperienceIds.GeneralMerge when hasGeneralMapping => Get("GeneralMergeMemoryMapped"),
            ExperienceIds.GeneralMerge => Get("GeneralMergeMemoryEmpty"),
            ExperienceIds.AbMerge => Get("AbMergeMemorySummary"),
            _ => Get("MergeModeReserved"),
        };
    }

    public string GetStandardMergeSupportSummary(string ic, bool supported, string requiredSlots)
    {
        return supported
            ? Format("StandardMergeSupported", ic, requiredSlots)
            : Format("StandardMergeUnsupported", ic);
    }

    public string GetMergeReadinessStatus(string mode, string ic, string requiredSlots, bool isStandardMergeSupported, int generalMappingFileCount)
    {
        return mode switch
        {
            ExperienceIds.StandardMerge when isStandardMergeSupported => Format("StandardMergeDropFiles", ic, requiredSlots),
            ExperienceIds.StandardMerge => Format("StandardMergeUnavailable", ic),
            ExperienceIds.GeneralMerge when generalMappingFileCount > 0 => Format("GeneralMergeMapped", ic, generalMappingFileCount),
            ExperienceIds.GeneralMerge => Format("GeneralMergeNeedsMapping", ic),
            _ => Get("AbMergeReserved"),
        };
    }

    public string GetReportHistoryStorageSummary(string byteCount)
    {
        return Format("ReportHistoryStorageSummary", byteCount);
    }

    public string GetReportHistoryStorageWarning(string total, string limit)
    {
        return Format("ReportHistoryStorageWarning", total, limit);
    }

    public string GetReportActionLabel(bool hasLoadedReport)
    {
        return hasLoadedReport
            ? Get("OpenReport")
            : Get("NoReport");
    }

    public string GetReportActionStatus(bool hasLoadedReport, string loadedStatus)
    {
        return hasLoadedReport
            ? loadedStatus switch
            {
                "Load failed" => ReportLoadFailedStatus,
                "report-json" => Get("ReportLoadError"),
                _ => loadedStatus,
            }
            : Get("BuildCreatesReport");
    }

    public string ReportLoadFailedToast => Get(nameof(ReportLoadFailedToast));
    public string ReportLoadFailedStatus => Get(nameof(ReportLoadFailedStatus));
    public string ReportLoadFailedLabel => Get(nameof(ReportLoadFailedLabel));

    public string FormatReportLoadedToast(string sourceName)
    {
        return Format("ReportLoadedToast", sourceName);
    }

    public string FormatReportIssueToast(string sourceName)
    {
        return Format("ReportIssueToast", sourceName);
    }

    public string FormatReportSavedToast(string destinationName, bool bestEffortProviderWrite = false)
    {
        return bestEffortProviderWrite
            ? Format("ReportSavedWithCleanupWarning", destinationName)
            : Format("ReportSavedToast", destinationName);
    }

    public string FormatReportGeneratedToast(string action)
    {
        return Format("ReportGeneratedToast", action);
    }

    public string FormatReportSaveFailedToast(string? destinationName)
    {
        return string.IsNullOrWhiteSpace(destinationName) ? Get("ReportSaveFailedToast")
            : Format("ReportSaveFailedDestinationToast", destinationName);
    }

    public string FormatVerifiedFirmwareContextToast(string selectionLabel, byte chipNumber)
    {
        return Format("VerifiedFirmwareContextToast", selectionLabel, chipNumber);
    }

    internal string GetLocalStateReadFailure(LocalStateSaveTarget target, string path)
    {
        return Format(target == LocalStateSaveTarget.Preferences
            ? "LocalStatePreferencesReadFailed" : "LocalStateReportHistoryReadFailed", path);
    }

    internal string GetRuleActionFailure(RuleFileAction action, string? path)
    {
        string key = action switch
        {
            RuleFileAction.Open => path is null ? "RuleActionOpenUnavailable" : "RuleActionOpenFailed",
            RuleFileAction.Save => path is null ? "RuleActionSaveUnavailable" : "RuleActionSaveFailed",
            RuleFileAction.SaveAs => path is null ? "RuleActionSaveAsUnavailable" : "RuleActionSaveAsFailed",
            _ => throw new ArgumentOutOfRangeException(nameof(action)),
        };
        return Format(key, path);
    }
}

#pragma warning restore CS1591
