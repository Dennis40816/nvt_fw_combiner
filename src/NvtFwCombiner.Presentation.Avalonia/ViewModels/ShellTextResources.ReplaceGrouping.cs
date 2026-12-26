#pragma warning disable CS1591

using NvtFwCombiner.Application.Authoring;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    private string GetCtrlRamInputTitle(
        string declaredTitle,
        ReplaceRegionGroup regionGroup,
        CtrlRamInputDescriptionFacts? facts)
    {
        return facts is null
            ? declaredTitle
            : FormatCtrlRamInputTitle(
                facts.TitleStem,
                regionGroup,
                facts.IsShared,
                facts.RequiresDiffNfMerge);
    }

    private string FormatCtrlRamInputTitle(
        string titleStem,
        ReplaceRegionGroup regionGroup,
        bool isShared,
        bool isDiffNfMergeOutput)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(titleStem);
        string groupSuffix = (regionGroup, isShared) switch
        {
            (ReplaceRegionGroup.Common, true) => Get("CtrlRamSharedSuffix"),
            (ReplaceRegionGroup.Master, _) => Get("CtrlRamMasterSuffix"),
            (ReplaceRegionGroup.SlaveRight, _) => Get("CtrlRamSlaveRightSuffix"),
            (ReplaceRegionGroup.SlaveLeft, _) => Get("CtrlRamSlaveLeftSuffix"),
            (ReplaceRegionGroup.Cascade or
                ReplaceRegionGroup.Common or
                ReplaceRegionGroup.Base or
                ReplaceRegionGroup.Other, _) => string.Empty,
            _ => throw new ArgumentOutOfRangeException(nameof(regionGroup), regionGroup, null),
        };
        string title = $"{titleStem}{groupSuffix}";
        string diffNfMergeSuffix = Get("CtrlRamDiffNfMergeSuffix");
        return isDiffNfMergeOutput
            ? $"{title}{diffNfMergeSuffix}"
            : title;
    }

    private string GetCtrlRamInputDescription(
        string declaredDescription,
        CtrlRamInputDescriptionFacts? facts)
    {
        if (facts is null)
        {
            return declaredDescription;
        }
        string summary = facts.IsShared
            ? Format("CtrlRamSharedCount", facts.TargetRegionCount)
            : string.Join("\n", GetCtrlRamGuidanceFacts(facts).Select(row => $"{row.Label}: {row.Value}"));
        // Unusual multi-section inputs retain full mapping detail rather than losing a target.
        if (summary.Length == 0)
        {
            return FormatCtrlRamTechnicalDescription(facts);
        }
        string note = GetCtrlRamGuidanceNote(facts);
        return note.Length == 0 ? summary : $"{summary}\n{note}";
    }

    public IReadOnlyList<FirmwareSlotFactViewModel> GetCtrlRamGuidanceFacts(CtrlRamInputDescriptionFacts? facts)
    {
        if (facts is null)
        {
            return [];
        }
        IReadOnlyList<CtrlRamInputGuidanceTarget> inputs = facts.InputGuidanceTargets;
        CtrlRamInputGuidanceTarget first = inputs[0];
        string sizes = inputs.All(target => target.RequiredInputLength == first.RequiredInputLength)
            ? FormattableString.Invariant($"{first.RequiredInputLength:N0}\u00a0B")
            : string.Join("\n", inputs.Select(target => FormattableString.Invariant(
                $"{GetReplaceRegionGroupTitle(target.RegionGroup)}: {target.RequiredInputLength:N0}\u00a0B")));
        string targets = string.Join("\n", inputs.Select(target => inputs.Count == 1
            ? FormattableString.Invariant($"0x{target.TargetStart:X}")
            : FormattableString.Invariant($"{GetReplaceRegionGroupTitle(target.RegionGroup)}: 0x{target.TargetStart:X}")));
        return
        [
            new(Get("CtrlRamMaxSize"), sizes),
            new(Get("MemoryTargetAddressLabel"), targets),
        ];
    }

    public string GetCtrlRamGuidanceNote(CtrlRamInputDescriptionFacts? facts)
    {
        return facts?.RequiresDiffNfMerge == true
            ? Get("CtrlRamDiffNfMergeNote")
            : string.Empty;
    }

    /// <summary>Formats the full typed CtrlRAM mapping retained for technical details and reports.</summary>
    public string FormatCtrlRamTechnicalDescription(CtrlRamInputDescriptionFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        string sections = string.Join(Get("CtrlRamSectionSeparator"), facts.Sections.Select(section =>
            Format("CtrlRamTechnicalSection",
                UseOriginalEnglishText ? section.DisplayName
                    : FormatCtrlRamInputTitle(section.TitleStem, section.RegionGroup, false, false),
                section.MaximumLength, section.TargetStart)));
        string description = $"{facts.SourceFileName} · {sections}";
        return !facts.RequiresDiffNfMerge
            ? description
            : Format("CtrlRamDiffNfMergeRequired", description);
    }

    public string GetReplaceRegionGroupTitle(ReplaceRegionGroup group)
    {
        return group switch
        {
            ReplaceRegionGroup.Cascade => Get("TopologyCascade"),
            ReplaceRegionGroup.Common => Get("ReplaceGroupCommon"),
            ReplaceRegionGroup.Master => Get("ReplaceGroupMaster"),
            ReplaceRegionGroup.SlaveRight => Get("ReplaceGroupSlaveRight"),
            ReplaceRegionGroup.SlaveLeft => Get("ReplaceGroupSlaveLeft"),
            ReplaceRegionGroup.Base => Get("ReplaceGroupBase"),
            ReplaceRegionGroup.Other => Get("ReplaceGroupOther"),
            _ => throw new ArgumentOutOfRangeException(nameof(group), group, null),
        };
    }

    public string FormatReplaceSlotGroupSummary(ReplaceRegionGroup group, int count)
    {
        return group switch
        {
            ReplaceRegionGroup.Cascade => Format("ReplaceCascadeSummary", count),
            ReplaceRegionGroup.Base => Get("ReplaceBaseSummary"),
            ReplaceRegionGroup.Common or ReplaceRegionGroup.Master or
            ReplaceRegionGroup.SlaveRight or ReplaceRegionGroup.SlaveLeft or
            ReplaceRegionGroup.Other => Format("ReplaceAreasSummary", count),
            _ => throw new ArgumentOutOfRangeException(nameof(group), group, null),
        };
    }

    public string FormatAreaSelectionSummary(int selected, int total)
    {
        return selected == 0
            ? Format("ReplaceNoneSelected", total)
            : Format("ReplaceSelectedCount", selected, total);
    }

    public string GetGeneralSelectedFileInspectionIssue(GeneralSelectedFileInspectionIssue issue, string fileName)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return issue.Code switch
        {
            GeneralSelectedFileInspectionIssueCodes.InspectionFailed => Format("SelectedFileInspectionFailed", fileName),
            GeneralSelectedFileInspectionIssueCodes.SnapshotRequired => Format("SelectedFileSnapshotRequired", fileName),
            GeneralAuthoringIssueCodes.FileSizeExceeded => $"{Get("MappingFileSizeExceeded")}\n{FileFact(fileName)}\n{Get("MappingFileSizeExceededAction")}",
            _ => issue.Message,
        };
    }
}

#pragma warning restore CS1591
