using NvtFwCombiner.Application.Capabilities;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

/// <summary>Localizes typed Application blockers without deciding readiness or blocker priority.</summary>
internal static class CapabilityBlockerText
{
    internal static string FormatCapabilityActionBlocker(this ShellTextResources text, CapabilityActionBlocker blocker)
    {
        ArgumentNullException.ThrowIfNull(blocker);
        string? message = blocker.Code switch
        {
            "AB_FORMAT_CONFIGURATION_INVALID" => text.Get("BuildBlockerInvalidEventBufferFormat"),
            CapabilityActionReadinessIssueCodes.AuthoringUnavailable => text.Get("BuildBlockerAuthoringUnavailable"),
            CapabilityActionReadinessIssueCodes.ExecutionNotAdmitted => text.Get("BuildBlockerExecutionNotAdmitted"),
            CapabilityActionReadinessIssueCodes.InputBlocked => text.Get("BuildBlockerInputBlocked"),
            CapabilityActionReadinessIssueCodes.InputPending => text.Get("BuildBlockerInputPending"),
            CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked when
                blocker.HasUnavailableEnvironmentCause() => text.Get("BuildBlockerToolsUnavailable"),
            CapabilityActionReadinessIssueCodes.RuntimeDependencyBlocked => text.Get("BuildBlockerToolNotReady"),
            CapabilityActionReadinessIssueCodes.RuntimeSnapshotStale => text.Get("BuildBlockerToolStatusStale"),
            _ => null,
        };
        if (message is not null)
        {
            return message;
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
        return text.Get("BuildBlockerUnknown") + Environment.NewLine + action;
    }
}
