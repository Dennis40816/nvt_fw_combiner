using System.Collections.ObjectModel;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal static class ReplaceRegionGroupBuilder
{
    internal static void UpdateSlotGroups(
        ObservableCollection<FirmwareSlotGroupViewModel> target,
        IEnumerable<FirmwareSlotViewModel> slots,
        ShellTextResources text)
    {
        int index = 0;
        foreach (IGrouping<ReplaceRegionGroup, FirmwareSlotViewModel> grouping in slots
            .GroupBy(static slot => slot.RegionGroup).OrderBy(static group => group.Key))
        {
            FirmwareSlotViewModel[] current = [.. grouping.OrderBy(slot => slot.Title, StringComparer.Ordinal)];
            FirmwareSlotGroupViewModel? group = target.FirstOrDefault(candidate =>
                candidate.Slots[0].RegionGroup == grouping.Key);
            if (group is null)
            {
                group = new FirmwareSlotGroupViewModel(current, RegionGroupDefaultExpanded(grouping.Key), text);
                target.Insert(index, group);
            }
            else
            {
                group.UpdateSlots(current);
                group.ApplyText(text);
                int previousIndex = target.IndexOf(group);
                if (previousIndex != index) { target.Move(previousIndex, index); }
            }
            index++;
        }
        while (target.Count > index)
        {
            target[index].DisconnectSlots();
            target.RemoveAt(index);
        }
    }

    public static IReadOnlyList<MemoryCoverageLogicalItemViewModel> CreateLogicalItems(
        IEnumerable<MemoryCoverageSegmentViewModel> segments,
        ShellTextResources text)
    {
        ArgumentNullException.ThrowIfNull(segments);
        ArgumentNullException.ThrowIfNull(text);
        return Array.AsReadOnly(
        [
            .. segments
                .Where(static segment => segment.IsPrimaryContent)
                .OrderBy(static segment => segment.RangeStart ?? long.MaxValue)
                .Select(segment => (
                    Key: segment.LogicalCoverageGroupId ??
                        throw new InvalidOperationException(
                            "Application memory projection must publish one logical coverage group id."),
                    Segment: segment))
                .GroupBy(static entry => entry.Key, StringComparer.Ordinal)
                .Select(group => new MemoryCoverageLogicalItemViewModel(group.Select(static entry => entry.Segment), text)),
        ]);
    }

    private static bool RegionGroupDefaultExpanded(ReplaceRegionGroup group)
    {
        return group is ReplaceRegionGroup.Cascade or
            ReplaceRegionGroup.Common or
            ReplaceRegionGroup.Master;
    }

}
