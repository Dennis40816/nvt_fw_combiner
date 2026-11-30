// Copyright (c) 2026 Dennis Liu. All rights reserved.
using Avalonia.Controls;
using Avalonia.VisualTree;
using NvtFwCombiner.Presentation.Avalonia.ViewModels;

namespace NvtFwCombiner.Presentation.Avalonia.Views;

public sealed partial class MergeWorkspace
{
    private MergeIssueProjection? _locatedProjection;
    private string? _locatedKey;

    private void SyncIssueLocation()
    {
        if (!IsEffectivelyVisible || Merge?.Issues.Projection is not { } projection ||
            (ReferenceEquals(_locatedProjection, projection) && _locatedKey == projection.SelectedKey))
        {
            return;
        }
        _locatedProjection = projection;
        _locatedKey = projection.SelectedKey;
        if (projection.SelectedOutputRanges.Count > 0) { return; }
        foreach (CompositionIssueOccurrence occurrence in projection.SelectedOccurrences)
        {
            string? slot = occurrence.NavigationTarget is CompositionIssueSlotTarget input ? input.SlotId :
                occurrence.Locations.Select(static location => location.SlotId).FirstOrDefault(static id => id is not null);
            string? mapping = occurrence.NavigationTarget is CompositionIssueMappingTarget field ? field.MappingId :
                occurrence.Locations.Select(static location => location.MappingId).FirstOrDefault(static id => id is not null);
            Control? target = slot is null ? null : this.GetVisualDescendants().OfType<FirmwareSlotCard>()
                .FirstOrDefault(card => card.DataContext is FirmwareSlotViewModel model &&
                    (model.InspectedSlotId ?? model.SlotId) == slot);
            target ??= mapping is null ? null : this.GetVisualDescendants().OfType<GeneralMappingRow>()
                .FirstOrDefault(row => row.DataContext is GeneralMergeMappingViewModel model && model.MappingId == mapping);
            if (target is not null)
            {
                target.BringIntoView();
                return;
            }
        }
    }
}
