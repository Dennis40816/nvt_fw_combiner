// Resource bags intentionally expose concise bindable labels; per-label XML comments add noise.
#pragma warning disable CS1591

using NvtFwCombiner.Application.MemoryLayout;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    public string GetMemoryEndFlagTitle(MemoryLayoutEndFlag flag)
    {
        return Get(flag.IsPending ? "MemoryEndFlagSearchRange" : flag.IsExpected ? "MemoryEndFlagExpectedTitle" : "MemoryEndFlagTitle");
    }
    public string FormatMemoryEndFlag(MemoryLayoutEndFlag flag)
    {
        if (flag.IsPending) { return Get("MemoryEndFlagPending"); }
        string position = flag.IsExpected
            ? Format("MemoryEndFlagExpected", OutputLayoutPanelText.Address(flag.ExpectedMarker!.Value))
            : OutputLayoutPanelText.Address(flag.Marker!.Value);
        string rule = flag.IsMismatch
            ? Format("MemoryEndFlagDifference", OutputLayoutPanelText.Address(flag.ExpectedMarker!.Value),
                (flag.Marker - flag.ExpectedMarker)!.Value.ToString("+0;-0;0", System.Globalization.CultureInfo.InvariantCulture))
            : flag.ExpectedMarker is null ? Get("MemoryEndFlagRuleMissing") : Get("MemoryEndFlagMatches");
        return string.Join(" · ", new string?[] { position, rule, flag.IsSourcePosition ? Get("MemoryEndFlagSource") : null }
            .Where(static value => value is not null));
    }

    public string MemoryLayoutUnavailableTitle => Get(nameof(MemoryLayoutUnavailableTitle));
    public string MemoryLayoutUnavailableDetail => Get(nameof(MemoryLayoutUnavailableDetail));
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

    public string MemoryTargetAddressLabel => Get(nameof(MemoryTargetAddressLabel));
    public string MemoryAddressSpaceLabel => Get(nameof(MemoryAddressSpaceLabel));
    public string OutputLayoutFromLabel => Get(nameof(OutputLayoutFromLabel));
    public string OutputLayoutBytesLabel => Get(nameof(OutputLayoutBytesLabel));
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

    public (string Label, string Detail) GetBlockingInputText(MemoryLayoutPendingDisplay pending, FirmwareSlotViewModel slot)
    {
        string input = GetInputLabel(pending.ArtifactKind, slot.Title);
        string? file = FileFact(Path.GetFileName(slot.FilePath));
        if (pending.AvailabilityIssue == MemoryInputAvailabilityIssue.InspectionFailed)
        {
            return (FirmwareInspectionFailedTitle, FactsAndAction(file, Get("MemoryReselectInput")));
        }
        string label = Format("MemoryInputNeedsAttention", input);
        if (pending.AuthoringIssues is { Count: > 0 })
        {
            return (label, FactsAndAction(file, Get("MergeIssueInputErrorAction")));
        }
        return pending.AvailabilityIssue == MemoryInputAvailabilityIssue.ContentChanged ? (label, FirmwareInspectionStaleFileStatus)
            : pending.Inspection is { } status ? (label, status.IsTerminal ? GetInputSlotInspectionStatus(status, input) : GetDpInputSelectionReadinessDetail(status.SelectionReadiness))
            : (Format("MemoryReviewInput", input), FactsAndAction(file, Get("MemoryReselectInput")));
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

    private string GetMemoryPlanSourceLabel(MemoryLayoutSegment segment)
    {
        if (segment.SourceSpaceId is null)
        {
            string[] contributors = [.. segment.ContributingOperations
                .SelectMany(static operation => operation.ExclusiveMergeSlots)
                .Select(slot => ArtifactSource(MemoryLayoutProjector.GetArtifactKind(slot.SourceSpaceId), slot.SourceSpaceId))];
            if (contributors.Length > 0) { return string.Join(MemoryContributingSourceSeparator, contributors); }
        }

        if (segment.IsReferenceContent) { return Get("MemorySourceBaseFirmware"); }
        if (segment.SourceSpaceId is { } source)
        {
            return DynamicCtrlRamReplacementIds.TryFormatDisplayLabel(source, out string label)
                ? segment.ContentRole == MemoryContentRole.CtrlRam
                    ? DynamicCtrlRamReplacementIds.FormatRegionDisplayLabel(segment.BankRegion?.LocalRegion.RegionId ?? segment.RegionId)
                    : label
                : ArtifactSource(segment.SourceKind, source);
        }

        (bool initialized, string value, _) = GetMemoryUnassignedSource(segment.InitializationFillByte);
        return initialized ? $"{MemoryInitializationLabel}: {value}" : value;
    }

    internal string GetMemorySourceLabel(MemoryLayoutSegment segment)
    {
        return segment.InitializationFillByte is { } fill ? $"0x{fill:X2}"
            : segment.ContentSource is { } content && content.SourceSpaceId != segment.SourceSpaceId
            ? ArtifactSource(content.ArtifactKind, content.SourceSpaceId) : GetMemoryPlanSourceLabel(segment);
    }

    private string ArtifactSource(MemoryArtifactKind kind, string identity)
    {
        return kind switch
        {
            MemoryArtifactKind.Dp => "DP BIN",
            MemoryArtifactKind.DpReplacement => Get("MemorySourceDpReplacementBin"),
            MemoryArtifactKind.Tp => "TP BIN",
            MemoryArtifactKind.Ldc => "LDC BIN",
            MemoryArtifactKind.LdcReplacement => Get("MemorySourceLdcReplacementBin"),
            MemoryArtifactKind.Reference => Get("MemorySourceBaseFirmware"),
            MemoryArtifactKind.DpAb => "DP AB",
            MemoryArtifactKind.TpA => "TPA",
            MemoryArtifactKind.TpB or MemoryArtifactKind.TpBWork => "TPB",
            MemoryArtifactKind.Other => identity,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
    }

    public static string GetCtrlRamRegionTechnicalLabel(CtrlRamRegionRole role)
    {
        string label = GetMemoryFocusLabel(role);
        return role is CtrlRamRegionRole.DiffDlm or CtrlRamRegionRole.Other ? label : $"{label} CtrlRAM";
    }
}

#pragma warning restore CS1591
