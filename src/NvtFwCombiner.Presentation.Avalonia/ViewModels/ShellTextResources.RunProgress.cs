using System.Globalization;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    /// <summary>Returns the localized label for an Application-owned composition phase.</summary>
    public string GetCompositionRunPhaseLabel(CompositionRunPhase phase)
    {
        return phase switch
        {
            CompositionRunPhase.Preparing => Get("CompositionRunPhasePreparing"),
            CompositionRunPhase.ReadingInputs => Get("CompositionRunPhaseReadingInputs"),
            CompositionRunPhase.ExecutingComposition => Get("CompositionRunPhaseExecutingComposition"),
            CompositionRunPhase.RunningExternalProcessor => Get("CompositionRunPhaseRunningExternalProcessor"),
            CompositionRunPhase.ValidatingOutput => Get("CompositionRunPhaseValidatingOutput"),
            CompositionRunPhase.CommittingOutput => Get("CompositionRunPhaseCommittingOutput"),
            CompositionRunPhase.PreparingReport => Get("CompositionRunPhasePreparingReport"),
            _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, null),
        };
    }

    /// <summary>Returns the localized post-commit label while the report completes on a worker.</summary>
    internal string CompositionArtifactCommittedLabel => Get(nameof(CompositionArtifactCommittedLabel));

    /// <summary>Returns the localized label after the complete report becomes reviewable.</summary>
    internal string CompositionReportReadyLabel => Get(nameof(CompositionReportReadyLabel));

    /// <summary>Returns the localized terminal label when a committed output has no reviewable report.</summary>
    internal string CompositionReportUnavailableLabel => Get(nameof(CompositionReportUnavailableLabel));

    /// <summary>Gets the run-result title for a committed Build output whose report is unavailable.</summary>
    internal string CommittedOutputReportUnavailableTitle => Get(nameof(CommittedOutputReportUnavailableTitle));

    /// <summary>Gets the report failure shown when cancellation arrives after the output commit.</summary>
    internal string CommittedOutputCancelledReportFailure => Get(nameof(CommittedOutputCancelledReportFailure));

    /// <summary>Formats the committed output receipt that remains visible without its report.</summary>
    internal string FormatCommittedOutputReportUnavailableDetail(
        long outputSize,
        string outputSha256,
        string reportFailure)
    {
        return Format("CommittedOutputReportUnavailableDetail", outputSize, outputSha256, reportFailure);
    }

    /// <summary>Formats the lifecycle ordinal without presenting it as byte completion.</summary>
    public string FormatCompositionRunStepOrdinal(int currentStep, int stepCount)
    {
        return Format("CompositionRunStepOrdinal", currentStep, stepCount);
    }

    /// <summary>Formats the screen-reader live status for one Application phase transition.</summary>
    public string FormatCompositionRunProgressStatus(int currentStep, int stepCount, string phaseLabel)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(phaseLabel);
        return string.Create(
            CultureInfo.CurrentCulture,
            $"{FormatCompositionRunStepOrdinal(currentStep, stepCount)}: {phaseLabel}");
    }

    internal string FormatCompositionRunStepAccessibleLabel(
        string phaseLabel,
        CompositionRunProgressStepState state)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(phaseLabel);
        string stateLabel = state switch
        {
            CompositionRunProgressStepState.Pending => Get("CompositionRunProgressStepStatePending"),
            CompositionRunProgressStepState.Active => Get("CompositionRunProgressStepStateActive"),
            CompositionRunProgressStepState.Completed => Get("CompositionRunProgressStepStateCompleted"),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
        };
        return string.Create(CultureInfo.CurrentCulture, $"{phaseLabel}: {stateLabel}");
    }
}
