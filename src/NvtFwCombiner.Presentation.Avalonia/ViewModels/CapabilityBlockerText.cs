using NvtFwCombiner.Application.Authoring;
using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localizes typed Application blockers without deciding readiness or blocker priority.</summary>
internal static class CapabilityBlockerText
{
    private static string? WorkflowFact(this ShellTextResources text, string? workflow)
    {
        return string.IsNullOrEmpty(workflow) ? null
            : text.Format("MergeIssueFileFacts", text.Get("SystemActivityCategoryWorkflow"), workflow);
    }

    internal static string FormatCapabilityActionBlocker(this ShellTextResources text, CapabilityActionBlocker blocker,
        IEnumerable<FirmwareSlotViewModel>? slots = null, string? workflow = null)
    {
        ArgumentNullException.ThrowIfNull(blocker);
        string? message = blocker.Code switch
        {
            "AB_FORMAT_CONFIGURATION_INVALID" => text.Get("BuildBlockerInvalidEventBufferFormat"),
            CapabilityActionReadinessIssueCodes.AuthoringUnavailable => text.Get("BuildBlockerAuthoringUnavailable"),
            CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted => text.Get("BuildBlockerExecutionNotAdmitted"),
            CapabilityActionReadinessIssueCodes.InputBlocked => text.Get("BuildBlockerInputBlocked"),
            CapabilityActionReadinessIssueCodes.InputPending when blocker.InputLifecycle == AuthoringSlotLifecycle.Checking =>
                text.Get("BuildBlockerChecking"),
            CapabilityActionReadinessIssueCodes.InputPending when blocker.NextAction == CapabilityReadinessNextAction.SelectAvailableRoute =>
                text.Get("ReplaceModeMissing"),
            CapabilityActionReadinessIssueCodes.InputPending => text.Get("BuildBlockerInputPending"),
            CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked when
                blocker.HasUnavailableEnvironmentCause() => text.Get("BuildBlockerToolsUnavailable"),
            CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked => text.Get("BuildBlockerToolNotReady"),
            CapabilityActionReadinessIssueCodes.RuntimeSnapshotStale => text.Get("BuildBlockerToolStatusStale"),
            _ => null,
        };
        if (message is not null)
        {
            string? fact = blocker.Code == CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted ? text.WorkflowFact(workflow) : null;
            if (blocker.Code is CapabilityActionReadinessIssueCodes.InputBlocked or CapabilityActionReadinessIssueCodes.InputPending &&
                slots is not null && MergeIssuePresentationViewModel.FindSlot(slots, blocker.SubjectId) is { } slot)
            {
                fact = slot.HasFile ? $"{slot.Title} · {slot.DisplayName}" : text.Format("MergeIssueFileFacts", text.Get("InputWord"), slot.Title);
            }
            else if (blocker.Code == CapabilityActionReadinessIssueCodes.InputPending &&
                blocker.NextAction == CapabilityReadinessNextAction.LoadRequiredInput && blocker.InputLifecycle is null && slots is not null)
            {
                string[] missing = [.. slots.Where(static item => !item.IsOptional && !item.HasFile).Select(static item => item.Title)];
                fact = missing.Length == 0 ? null : text.Format("MergeIssueFileFacts",
                    text.Get(missing.Length == 1 ? "InputWord" : "ReportTabInputs"), string.Join(", ", missing));
            }
            return string.IsNullOrEmpty(fact) ? message : message.Replace("\n", $"\n{fact}\n", StringComparison.Ordinal);
        }
        string action = blocker.NextAction switch
        {
            CapabilityReadinessNextAction.SelectAvailableRoute => text.Get("BuildActionSelectAvailableRoute"),
            CapabilityReadinessNextAction.LoadRequiredInput => text.Get("BuildActionLoadRequiredInput"),
            CapabilityReadinessNextAction.CorrectInput => text.Get("BuildActionCorrectInput"),
            CapabilityReadinessNextAction.ReviewConfiguration => text.Get("BuildActionReviewConfiguration"),
            CapabilityReadinessNextAction.ReviewCompilation => text.Get("BuildActionReviewCompilation"),
            CapabilityReadinessNextAction.RefreshRuntimeDependencies => text.Get("BuildActionRefreshRuntimeDependencies"),
            _ => throw new ArgumentOutOfRangeException(
                nameof(blocker),
                blocker.NextAction,
                null),
        };
        return text.Get("BuildBlockerUnknown") + Environment.NewLine + ShellTextResources.FactsAndAction(text.WorkflowFact(workflow), action);
    }
}
