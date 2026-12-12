using System.Globalization;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ShellTextResources
{
    /// <summary>Returns the localized label for an Application-owned composition phase.</summary>
    public string GetCompositionRunPhaseLabel(CompositionRunPhase phase)
    {
        return phase switch
        {
            CompositionRunPhase.Preparing => SelectLanguage("Preparing run", "準備執行"),
            CompositionRunPhase.ReadingInputs => SelectLanguage("Reading input files", "讀取輸入檔案"),
            CompositionRunPhase.ExecutingComposition => SelectLanguage("Executing composition", "執行韌體合成"),
            CompositionRunPhase.RunningExternalProcessor => SelectLanguage("Running external processor", "執行外部處理器"),
            CompositionRunPhase.ValidatingOutput => SelectLanguage("Validating output", "驗證輸出"),
            CompositionRunPhase.CommittingOutput => SelectLanguage("Committing output", "寫入輸出檔案"),
            CompositionRunPhase.PreparingReport => SelectLanguage("Preparing report", "準備報告"),
            _ => throw new ArgumentOutOfRangeException(nameof(phase), phase, null),
        };
    }

    /// <summary>Returns the localized post-commit label while the report completes on a worker.</summary>
    internal string CompositionArtifactCommittedLabel => SelectLanguage(
        "Output ready; preparing report in background", "輸出已就緒，正在背景整理報告");

    /// <summary>Returns the localized label after the complete report becomes reviewable.</summary>
    internal string CompositionReportReadyLabel => SelectLanguage("Report ready", "報告已就緒");

    /// <summary>Returns the localized terminal label when a committed output has no reviewable report.</summary>
    internal string CompositionReportUnavailableLabel => SelectLanguage(
        "Output ready; report unavailable", "輸出已就緒，報告無法使用");

    /// <summary>Gets the run-result title for a committed Build output whose report is unavailable.</summary>
    internal string CommittedOutputReportUnavailableTitle => SelectLanguage(
        "Build output committed; report unavailable",
        "Build 輸出已寫入，報告無法使用");

    /// <summary>Gets the report failure shown when cancellation arrives after the output commit.</summary>
    internal string CommittedOutputCancelledReportFailure => SelectLanguage(
        "Cancelled after output commit.",
        "輸出寫入後已取消。");

    /// <summary>Formats the committed output receipt that remains visible without its report.</summary>
    internal string FormatCommittedOutputReportUnavailableDetail(
        long outputSize,
        string outputSha256,
        string reportFailure)
    {
        return SelectLanguage(
            string.Create(
                CultureInfo.CurrentCulture,
                $"{outputSize} bytes / SHA-256 {outputSha256}. Report unavailable: {reportFailure}"),
            string.Create(
                CultureInfo.CurrentCulture,
                $"{outputSize} 位元組 / SHA-256 {outputSha256}。報告無法使用：{reportFailure}"));
    }

    /// <summary>Formats the lifecycle ordinal without presenting it as byte completion.</summary>
    public string FormatCompositionRunStepOrdinal(int currentStep, int stepCount)
    {
        return Language == ShellLanguage.ChineseTraditional
            ? string.Create(CultureInfo.CurrentCulture, $"步驟 {currentStep}/{stepCount}")
            : string.Create(CultureInfo.CurrentCulture, $"Step {currentStep} of {stepCount}");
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
            CompositionRunProgressStepState.Pending => SelectLanguage("pending", "尚未開始"),
            CompositionRunProgressStepState.Active => SelectLanguage("in progress", "執行中"),
            CompositionRunProgressStepState.Completed => SelectLanguage("completed", "已完成"),
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
        };
        return string.Create(CultureInfo.CurrentCulture, $"{phaseLabel}: {stateLabel}");
    }
}
