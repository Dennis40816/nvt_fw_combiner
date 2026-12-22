using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Projects Build-start selected-file refusals through the existing clear action and shell toast.</summary>
internal sealed class SelectedFileChangePresentation(
    WorkflowSessionPresentationViewModel workflow,
    Func<WorkflowInspectionContext, IEnumerable<FirmwareSlotViewModel>> inspectionSlots,
    Func<ShellTextResources> text,
    Action<string, string> showToast)
{
    private static bool Supports(CompositionRunContext context)
    {
        return context.Mode is ExperienceIds.StandardMerge or ExperienceIds.AbMerge or ExperienceIds.CtrlRamReplace;
    }

    private static bool IsSelectedFileIssue(CompositionIssue issue)
    {
        return issue.Code is CompositionRunIssueCodes.InputArtifactContentSnapshotMismatch or
            CompositionPlanningIssueCodes.InputArtifactReadFailed;
    }

    internal SelectedFileChangeAttempt? Capture(CompositionRunContext context)
    {
        if (!Supports(context) ||
            context.AcceptedSession is not { } session ||
            workflow.ActiveInspectionContext is not { } inspectionContext ||
            !IsContextCurrent(context, inspectionContext) || !context.IsPublicationCurrent)
        {
            return null;
        }

        SelectedFileChangeInput[] inputs =
        [
            .. from status in session.InputSlotStatuses
               from slot in inspectionSlots(inspectionContext)
               let addressSpaceId = inspectionContext.IsAbMerge
                   ? workflow.AbMergeAddressSpaceBySlotId.GetValueOrDefault(slot.SlotId)
                   : slot.AddressSpaceId
               where slot.HasFile && StringComparer.Ordinal.Equals(addressSpaceId, status.AddressSpaceId)
               select new SelectedFileChangeInput(status.AddressSpaceId, slot, slot.FilePath!,
                   slot.CurrentInspectionProjection, workflow.GetPickerSelectionVersion(slot)),
        ];
        return new SelectedFileChangeAttempt(context, inspectionContext, workflow.CapturePickerContextVersion(), inputs);
    }

    internal async Task ApplyAsync(
        SelectedFileChangeAttempt? attempt, IReadOnlyList<CompositionIssue> issues, Func<bool> mayPublish)
    {
        if (attempt is null || !attempt.Context.IsPublicationCurrent ||
            attempt.ContextVersion != workflow.CapturePickerContextVersion() ||
            !IsContextCurrent(attempt.Context, attempt.InspectionContext))
        {
            return;
        }

        HashSet<string?> affectedIds = issues.Where(IsSelectedFileIssue)
            .Select(static issue => issue.OperationId).ToHashSet(StringComparer.Ordinal);
        SelectedFileChangeInput[] affected =
        [
            .. attempt.Inputs.Where(input => affectedIds.Contains(input.BindingId) &&
                inspectionSlots(attempt.InspectionContext).Contains(input.Slot) &&
                StringComparer.Ordinal.Equals(input.Slot.FilePath, input.Path) &&
                input.SelectionVersion == workflow.GetPickerSelectionVersion(input.Slot) &&
                ReferenceEquals(input.Slot.CurrentInspectionProjection, input.Inspection)),
        ];
        if (affected.Length == 0)
        {
            return;
        }

        string names = string.Join(", ", affected.Select(static input => Path.GetFileName(input.Path)).Distinct(StringComparer.Ordinal));
        await workflow.ClearSlotFilesAsync(
            [.. affected.Select(static input => input.Slot).Distinct()], preserveOtherSelections: true);
        if (mayPublish() && IsContextCurrent(attempt.Context, attempt.InspectionContext))
        {
            ShellTextResources currentText = text();
            showToast(currentText.SelectedFilesChangedTitle(), currentText.FormatSelectedFilesChanged(names));
        }
    }

    private bool IsContextCurrent(CompositionRunContext context, WorkflowInspectionContext inspectionContext)
    {
        return workflow.ActiveInspectionContext == inspectionContext && inspectionContext.Mode == context.Mode &&
            StringComparer.Ordinal.Equals(workflow.SelectedIc, context.Ic) &&
            StringComparer.Ordinal.Equals(workflow.SelectedNumber, context.Number);
    }
}

internal sealed record SelectedFileChangeAttempt(
    CompositionRunContext Context,
    WorkflowInspectionContext InspectionContext,
    long ContextVersion,
    SelectedFileChangeInput[] Inputs);

internal sealed record SelectedFileChangeInput(
    string BindingId,
    FirmwareSlotViewModel Slot,
    string Path,
    FirmwareInspectionSnapshot? Inspection,
    long SelectionVersion);
