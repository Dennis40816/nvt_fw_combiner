using System.Runtime.CompilerServices;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class WorkflowSessionPresentationViewModel
{
    private readonly ConditionalWeakTable<object, PickerSelectionVersion> _pickerSelectionVersions = [];
    private long _pickerContextVersion;
    private PickerContextSnapshot? _observedPickerContext;

    internal long CapturePickerContextVersion()
    {
        ObservePickerContextTransition();
        return _pickerContextVersion;
    }

    internal long GetPickerSelectionVersion(object target)
    {
        _ = _pickerSelectionVersions.TryGetValue(target, out PickerSelectionVersion? version);
        return version?.Value ?? 0;
    }

    private static bool CanPickFile(object target)
    {
        return target is FirmwareSlotViewModel { CanSelectFile: true } or
            GeneralMappingRowViewModel { CanSelectFile: true };
    }

    internal WorkflowPickerSelectionLease? BeginFirmwarePickerSelection(
        string slotId,
        object target)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(slotId);
        ArgumentNullException.ThrowIfNull(target);

        if (!IsWorkflowLoaded)
        {
            EnsureWorkflowLoaded();
            RefreshContextState();
        }

        ObservePickerContextTransition();
        return IsWorkflowLoaded &&
            ActiveInspectionContext is { } context &&
            ReferenceEquals(FindPickerSelectionTarget(context, slotId), target) &&
            CanPickFile(target)
                ? new WorkflowPickerSelectionLease(slotId, context, _pickerContextVersion,
                    SelectedIc, SelectedNumber, target, AdvancePickerSelectionVersion(target))
                : null;
    }

    internal void InvalidatePickerSelection(object target)
    {
        ArgumentNullException.ThrowIfNull(target);
        _ = AdvancePickerSelectionVersion(target);
    }

    private bool TryAcceptPickerSelection(
        WorkflowPickerSelectionLease? lease,
        WorkflowInspectionContext context,
        object? target)
    {
        if (target is null)
        {
            return lease is null;
        }

        ObservePickerContextTransition();
        if (lease is not null &&
            (!CanPickFile(target) || lease.Context != context || lease.ContextVersion != _pickerContextVersion ||
             lease.IcId != SelectedIc || lease.Number != SelectedNumber ||
             !ReferenceEquals(lease.Target, target) || lease.TargetVersion != GetPickerSelectionVersion(target)))
        {
            return false;
        }

        // A drop or direct assignment also supersedes a still-open picker, even for the same path.
        InvalidatePickerSelection(target);
        return true;
    }

    private object? FindPickerSelectionTarget(
        WorkflowInspectionContext context,
        string slotId)
    {
        IEnumerable<GeneralMappingRowViewModel> mappings = context switch
        {
            { IsGeneralMerge: true } => _merge.GeneralMergeMappings,
            { IsGeneralReplace: true } => _replace.GeneralReplaceMappings,
            _ => [],
        };

        return (object?)mappings.FirstOrDefault(row => row.MappingId == slotId) ??
            FindInspectionSlot(context, slotId);
    }

    private long AdvancePickerSelectionVersion(object target)
    {
        PickerSelectionVersion version = _pickerSelectionVersions.GetValue(
            target,
            static _ => new PickerSelectionVersion());
        version.Value = checked(version.Value + 1);
        return version.Value;
    }

    private void ObservePickerContextTransition()
    {
        var current = new PickerContextSnapshot(
            _stateBindings.SelectedPage(),
            _merge.SelectedMergeMode,
            _replace.SelectedReplaceMode,
            SelectedIc,
            SelectedNumber);
        if (_observedPickerContext is { } previous && previous != current)
        {
            _pickerContextVersion = checked(_pickerContextVersion + 1);
        }

        _observedPickerContext = current;
    }

    private sealed class PickerSelectionVersion
    {
        internal long Value { get; set; }
    }

    private readonly record struct PickerContextSnapshot(
        ShellPage Page,
        string MergeMode,
        string ReplaceMode,
        string IcId,
        string Number);
}

internal sealed record WorkflowPickerSelectionLease(
    string SlotId,
    WorkflowInspectionContext Context,
    long ContextVersion,
    string IcId,
    string Number,
    object Target,
    long TargetVersion);
