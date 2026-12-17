// Resource bags intentionally expose concise bindable labels; per-label XML comments add noise.
#pragma warning disable CS1591

using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string FormatMemoryEndFlagAddress(long marker)
    {
        return Format("MemoryEndFlagActual", OutputLayoutPanelText.Address(marker));
    }
    public string GetMemoryEndFlagTitle(MemoryLayoutEndFlag flag)
    {
        return Get(flag.IsPending ? "MemoryEndFlagSearchRange" : flag.IsExpected ? "MemoryEndFlagExpectedTitle" : "MemoryEndFlagTitle");
    }
    public string FormatMemoryEndFlag(MemoryLayoutEndFlag flag)
    {
        if (flag.IsPending) { return Get("MemoryEndFlagPending"); }
        string position = flag.IsExpected
            ? Format("MemoryEndFlagExpected", OutputLayoutPanelText.Address(flag.ExpectedMarker!.Value))
            : Format("MemoryEndFlagActual", OutputLayoutPanelText.Address(flag.Marker!.Value));
        string rule = flag.IsMismatch
            ? Format("MemoryEndFlagDifference", OutputLayoutPanelText.Address(flag.ExpectedMarker!.Value),
                (flag.Marker - flag.ExpectedMarker)!.Value.ToString("+0;-0;0", System.Globalization.CultureInfo.InvariantCulture))
            : flag.ExpectedMarker is null ? Get("MemoryEndFlagRuleMissing") : Get("MemoryEndFlagMatches");
        return string.Join(" · ", new[] { position, rule, flag.IsSourcePosition ? Get("MemoryEndFlagSource") : null }
            .Where(static value => value is not null));
    }

    public string MemoryLayoutUnavailableTitle => Get(nameof(MemoryLayoutUnavailableTitle));
    public string MemoryLayoutUnavailableDetail => Get(nameof(MemoryLayoutUnavailableDetail));
    public string MemoryCtrlRamDetailLabel => Get(nameof(MemoryCtrlRamDetailLabel));
    public string MemorySectionContextDetail => Get(nameof(MemorySectionContextDetail));
    public string MemoryDpImageContextDetail => Get(nameof(MemoryDpImageContextDetail));
    public string MemoryTpOverlayContextDetail => Get(nameof(MemoryTpOverlayContextDetail));
    public string MemoryFocusHint => Get(nameof(MemoryFocusHint));

    public string FormatMemorySharedInputHint(string names)
    {
        return string.IsNullOrEmpty(names) ? MemoryFocusHint : Format("MemorySharedInputHint", names);
    }

    public string FormatMemoryCtrlRamTitle(CtrlRamRegionRole role, ReplaceRegionGroup group)
    {
        string title = GetCtrlRamRegionTechnicalLabel(role);
        return group is ReplaceRegionGroup.Master or ReplaceRegionGroup.SlaveRight or ReplaceRegionGroup.SlaveLeft
            ? $"{title} · {GetReplaceRegionGroupTitle(group)}" : title;
    }

    public string GetMemorySectionTitle(MemoryContentRole role)
    {
        return role switch
        {
            MemoryContentRole.Tp => "TP FW",
            MemoryContentRole.Dp => "DP",
            MemoryContentRole.Unmapped => Get("MemoryUnmapped"),
            MemoryContentRole.General or MemoryContentRole.TpBackup or MemoryContentRole.Ldc or
                MemoryContentRole.CustomerInformation or MemoryContentRole.Reserved or MemoryContentRole.CtrlRam => Get("MemoryContext"),
            _ => throw new ArgumentOutOfRangeException(nameof(role)),
        };
    }

    public static string GetMemoryFocusLabel(CtrlRamRegionRole role)
    {
        return role switch
        {
            CtrlRamRegionRole.Nf => "NF",
            CtrlRamRegionRole.Normal => Neutral.Get("MemoryFocusNormal"),
            CtrlRamRegionRole.Mp => "MP",
            CtrlRamRegionRole.Vn => "VN",
            CtrlRamRegionRole.Vector => Neutral.Get("MemoryFocusVector"),
            CtrlRamRegionRole.DiffDlm => "DiffDLM",
            CtrlRamRegionRole.Other => "CtrlRAM",
            _ => throw new ArgumentOutOfRangeException(nameof(role)),
        };
    }

    public string MemoryCustomerInformationLabel => Get(nameof(MemoryCustomerInformationLabel));
    public string MemoryProcessingDetailsLabel => Get(nameof(MemoryProcessingDetailsLabel));
    public string MemoryTargetAddressLabel => Get(nameof(MemoryTargetAddressLabel));
    public string MemoryAddressSpaceLabel => Get(nameof(MemoryAddressSpaceLabel));
    public string OutputLayoutFromLabel => Get(nameof(OutputLayoutFromLabel));
    public string OutputLayoutBytesLabel => Get(nameof(OutputLayoutBytesLabel));
    public string MemorySourceLabel => Get(nameof(MemorySourceLabel));
    public string MemoryContributingSourceSeparator => Get(nameof(MemoryContributingSourceSeparator));
    public string MemoryInitializationLabel => Get(nameof(MemoryInitializationLabel));
    public string MemorySourceNotAssignedLabel => Get(nameof(MemorySourceNotAssignedLabel));
    public string MemoryNoPlannedWritesDetail => Get(nameof(MemoryNoPlannedWritesDetail));
    public string MemorySourceNotAssignedDetail => Get(nameof(MemorySourceNotAssignedDetail));
    public (bool IsInitialization, string Value, string Detail) GetMemoryUnassignedSource(byte? initializationFillByte)
    {
        return initializationFillByte is { } fill
            ? (true, $"0x{fill:X2}", MemoryNoPlannedWritesDetail)
            : (false, MemorySourceNotAssignedLabel, MemorySourceNotAssignedDetail);
    }

    public string GetMemoryContentTitle(MemoryContentRole role, CtrlRamRegionRole ctrlRamRole)
    {
        return role switch
        {
            MemoryContentRole.Dp => "DP",
            MemoryContentRole.Tp => "TP",
            MemoryContentRole.TpBackup => Get("MemoryContentRoleTpBackup"),
            MemoryContentRole.Ldc => "LDC",
            MemoryContentRole.CustomerInformation => MemoryCustomerInformationLabel,
            MemoryContentRole.Reserved => Get("MemoryReserved"),
            MemoryContentRole.Unmapped => Get("MemoryUnmapped"),
            MemoryContentRole.CtrlRam => GetCtrlRamRegionTechnicalLabel(ctrlRamRole),
            MemoryContentRole.General => Get("MemoryContentRoleGeneral"),
            _ => throw new ArgumentOutOfRangeException(nameof(role)),
        };
    }

    public string FormatMemorySourceCaption(string sourceLabel)
    {
        return Format("MemorySourceCaption", sourceLabel);
    }

    public (string Label, string Detail) GetPendingInputText(MemoryArtifactKind artifactKind, string fallbackLabel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackLabel);
        return FormatPendingInputText(GetInputLabel(artifactKind, fallbackLabel));
    }

    public (string Label, string Detail) GetPendingInputText(MemoryPendingPrerequisite prerequisite)
    {
        return prerequisite switch
        {
            MemoryPendingPrerequisite.DpBin => FormatPendingInputText("DP BIN"),
            MemoryPendingPrerequisite.BaseBin => FormatPendingInputText("Base BIN"),
            MemoryPendingPrerequisite.CtrlRamReplacement => (
                Get("MemoryWaitingCtrlRam"),
                Get("MemoryWaitingCtrlRamDetail")),
            MemoryPendingPrerequisite.GeneralMergeSourceMapping => (
                Get("MemoryWaitingMapping"),
                Get("MemoryWaitingMappingDetail")),
            _ => throw new ArgumentOutOfRangeException(nameof(prerequisite), prerequisite, null),
        };
    }

    public string FormatBlockedByInputIssues(long count)
    {
        return Format(count == 1 ? "MemoryBlockedByInputIssuesSingle" : "MemoryBlockedByInputIssues", count);
    }

    public (string Label, string Detail) GetBlockingInputText(MemoryLayoutPendingDisplay pending, string fallbackLabel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fallbackLabel);
        string inputLabel = GetInputLabel(pending.ArtifactKind, fallbackLabel);
        string detail = pending.AvailabilityIssue == MemoryInputAvailabilityIssue.ContentChanged ? FirmwareInspectionStaleFileStatus
            : pending.AvailabilityIssue == MemoryInputAvailabilityIssue.InspectionFailed ? FirmwareInspectionFailedTitle
            : pending.AuthoringIssues is { Count: > 0 } issues ? string.Join(Environment.NewLine, issues.Select(static issue =>
                issue.OperationId is { } id ? $"{issue.Code} [{id}]: {issue.Message}" : $"{issue.Code}: {issue.Message}"))
            : pending.Inspection is { } status ? status.IsTerminal ? GetInputSlotInspectionStatus(status) : GetDpInputSelectionReadinessDetail(status.SelectionReadiness)
            : Format("MemoryReviewInput", inputLabel);
        return (Format("MemoryInputNeedsAttention", inputLabel), detail);
    }

    private (string Label, string Detail) FormatPendingInputText(string inputLabel)
    {
        return (
            Format("WaitingForInput", inputLabel),
            Format("MemoryWaitingInputDetail", inputLabel));
    }

    private static string GetInputLabel(MemoryArtifactKind artifactKind, string fallbackLabel)
    {
        return artifactKind switch
        {
            MemoryArtifactKind.Reference => "Base BIN",
            MemoryArtifactKind.Dp or MemoryArtifactKind.DpAb => "DP BIN",
            MemoryArtifactKind.Tp or MemoryArtifactKind.TpA or MemoryArtifactKind.TpB => "TP BIN",
            MemoryArtifactKind.Other or MemoryArtifactKind.DpReplacement or MemoryArtifactKind.Ldc or
                MemoryArtifactKind.LdcReplacement or MemoryArtifactKind.TpBWork => fallbackLabel,
            _ => throw new ArgumentOutOfRangeException(nameof(artifactKind)),
        };
    }

    public string GetMemoryPlanSourceLabel(MemoryPlanSource source)
    {
        if (source.Kind is MemoryPlanSourceKind.Technical or MemoryPlanSourceKind.Localized)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(source.DisplayText);
        }
        return source.Kind switch
        {
            MemoryPlanSourceKind.NoOutput => NoOutputLabel,
            MemoryPlanSourceKind.Reserved => Get("MemoryReserved"),
            MemoryPlanSourceKind.Unmapped => Get("MemoryUnmapped"),
            MemoryPlanSourceKind.BaseFirmware => Get("MemorySourceBaseFirmware"),
            MemoryPlanSourceKind.Output => Get("OutputLabel"),
            MemoryPlanSourceKind.DpBin => "DP BIN",
            MemoryPlanSourceKind.DpReplacementBin => Get("MemorySourceDpReplacementBin"),
            MemoryPlanSourceKind.TpBin => "TP BIN",
            MemoryPlanSourceKind.Tpb => "TPB",
            MemoryPlanSourceKind.LdcBin => "LDC BIN",
            MemoryPlanSourceKind.LdcReplacementBin => Get("MemorySourceLdcReplacementBin"),
            MemoryPlanSourceKind.CtrlRamBin => "CtrlRAM BIN",
            MemoryPlanSourceKind.DpAb => "DP AB",
            MemoryPlanSourceKind.Tpa => "TPA",
            MemoryPlanSourceKind.OverlapError => Get("MemorySourceOverlapError"),
            MemoryPlanSourceKind.Technical or MemoryPlanSourceKind.Localized => source.DisplayText!,
            _ => throw new ArgumentOutOfRangeException(nameof(source), source.Kind, null),
        };
    }

    public static string GetCtrlRamRegionTechnicalLabel(CtrlRamRegionRole role)
    {
        string label = GetMemoryFocusLabel(role);
        return role is CtrlRamRegionRole.DiffDlm or CtrlRamRegionRole.Other ? label : $"{label} CtrlRAM";
    }

    public string GetOutputLayoutStateLabel(
        MemoryWorkflowDisposition disposition,
        MemoryObservedChange observedChange)
    {
        return !Enum.IsDefined(disposition)
            ? throw new ArgumentOutOfRangeException(nameof(disposition), disposition, null)
            : observedChange switch
            {
                MemoryObservedChange.Changed => OutputLayoutChangedStateLabel,
                MemoryObservedChange.Unchanged => Get("MemoryObservedChangeUnchanged"),
                MemoryObservedChange.NotObserved => disposition switch
                {
                    MemoryWorkflowDisposition.WillWrite or MemoryWorkflowDisposition.DpAbBase or
                    MemoryWorkflowDisposition.TpaOverlay or MemoryWorkflowDisposition.TpbOverlay => Get("MemoryWillWrite"),
                    MemoryWorkflowDisposition.WillReplace => Get("MemoryWillReplace"),
                    MemoryWorkflowDisposition.Kept => OutputLayoutKeptStateLabel,
                    MemoryWorkflowDisposition.Resolved or MemoryWorkflowDisposition.Blank => string.Empty,
                    _ => throw new ArgumentOutOfRangeException(nameof(disposition), disposition, null),
                },
                _ => throw new ArgumentOutOfRangeException(nameof(observedChange), observedChange, null),
            };
    }

    public string FormatMemoryCoverageRangeSummary(int count, long? totalLength)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        string rangeCount = Format(count == 1 ? "MemoryRangeCountSingle" : "MemoryRangeCount", count);
        return totalLength is { } length
            ? Format("MemoryRangeTotal", rangeCount, length)
            : rangeCount;
    }

    public string GetMemoryCoveragePartialReplaceLabel()
    {
        return Get("MemoryCoveragePartialReplaceLabel");
    }

    public string FormatMemoryCoveragePartialReplaceDetail(string sourceLabel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceLabel);
        return Format("MemoryCoveragePartialReplaceDetail", sourceLabel);
    }

    public string GetMemoryPlanActionLabel(MemoryPlanActionKind action)
    {
        return action switch
        {
            MemoryPlanActionKind.Browse => BrowseLabel,
            MemoryPlanActionKind.Blocked => Get("BlockedLabel"),
            MemoryPlanActionKind.Restore => Get("MemoryActionRestore"),
            MemoryPlanActionKind.TransformAndOverlay => Get("MemoryActionTransformAndOverlay"),
            MemoryPlanActionKind.Postbuild => Get("MemoryActionPostbuild"),
            MemoryPlanActionKind.Copy => Get("MemoryActionCopy"),
            MemoryPlanActionKind.ReplaceAndCrc => Get("MemoryActionReplaceAndCrc"),
            MemoryPlanActionKind.Replace => Get("MemoryActionReplace"),
            MemoryPlanActionKind.Preserve => Get("MemoryActionPreserve"),
            MemoryPlanActionKind.Initialize => Get("MemoryActionInitialize"),
            MemoryPlanActionKind.Overlay => Get("MemoryActionOverlay"),
            MemoryPlanActionKind.Project => Get("MemoryActionProject"),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, null),
        };
    }

    public string GetMemoryPlanDetail(MemoryPlanDetailKind detail)
    {
        return detail switch
        {
            MemoryPlanDetailKind.Initialization => MemoryNoPlannedWritesDetail,
            MemoryPlanDetailKind.Unassigned => MemorySourceNotAssignedDetail,
            MemoryPlanDetailKind.ReferenceKept => GetOutputLayoutBaseDetail(false),
            MemoryPlanDetailKind.ReferenceRestored => GetOutputLayoutBaseDetail(true),
            MemoryPlanDetailKind.Source => throw new ArgumentException("Source detail requires the original source and disposition.", nameof(detail)),
            MemoryPlanDetailKind.ProtectedCustomerInformationFromDp => Get("MemoryDetailProtectedCustomerInformationFromDp"),
            MemoryPlanDetailKind.ProtectedCustomerInformationFromDpReplacement => Get("MemoryDetailProtectedCustomerInformationFromDpReplacement"),
            MemoryPlanDetailKind.ReservedUnwritten => Get("MemoryDetailReservedUnwritten"),
            MemoryPlanDetailKind.Unmapped => Get("MemoryDetailUnmapped"),
            MemoryPlanDetailKind.CopiedFromDp => Get("MemoryDetailCopiedFromDp"),
            MemoryPlanDetailKind.OverlaidFromTp => Get("MemoryDetailOverlaidFromTp"),
            _ => throw new ArgumentOutOfRangeException(nameof(detail), detail, null),
        };
    }

    public string FormatMemoryLayoutConflictDetail(IReadOnlyList<string> mappingIds)
    {
        ArgumentNullException.ThrowIfNull(mappingIds);
        string mappings = mappingIds.Count == 0
            ? Get("MemoryNoMappingIds")
            : string.Join(", ", mappingIds);
        return Format("MemoryMappingConflict", mappings);
    }

    public string FormatOutputLayoutSourceDetail(
        string sourceLabel,
        MemoryWorkflowDisposition disposition)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceLabel);
        return MemoryLayoutSegment.IsWriteDisposition(disposition)
            ? Format("MemoryWrittenFrom", sourceLabel)
            : Format("MemoryUsesSource", sourceLabel);
    }

    public string GetOutputLayoutBaseDetail(bool restores)
    {
        return restores
            ? Get("MemoryRestoreBase")
            : Get("MemoryKeepBase");
    }

    public string FormatMemoryLayoutTechnicalDetail(
        string regionId,
        byte? blankFillByte,
        IReadOnlyList<CompositionOperation> contributingOperations)
    {
        return string.Join("\n", FormatMemoryLayoutTechnicalFacts(regionId, blankFillByte, contributingOperations)
            .Select(fact => $"{fact.Label}: {fact.Value}"));
    }

    public IReadOnlyList<MemoryRegionFact> FormatMemoryLayoutTechnicalFacts(
        string regionId,
        byte? blankFillByte,
        IReadOnlyList<CompositionOperation> contributingOperations)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(regionId);
        ArgumentNullException.ThrowIfNull(contributingOperations);
        List<MemoryRegionFact> facts = [new(Get("MemoryRegionId"), regionId)];
        if (blankFillByte is { } fillByte)
        {
            facts.Add(new(Get("MemoryInitializationFact"),
                Format("MemoryBeforeWrites", fillByte)));
        }
        facts.Add(new(Get("MemoryOperation"), contributingOperations.Count == 0
            ? Get("MemoryNoOperation")
            : string.Join("\n", contributingOperations.Select(operation => Format("MemoryOperationSequence", operation.OperationId, operation.Sequence)))));
        return facts;
    }
}

#pragma warning restore CS1591
