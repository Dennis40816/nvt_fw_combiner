using System.Globalization;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private (List<ReportLineViewModel> Operations, List<ReportLineViewModel> Steps,
        List<ReportOperationFlowNodeViewModel> Flow, List<ReportPostbuildInvocationViewModel> Invocations)
        CreateOperationRows(IReadOnlyList<ReportOperationRead> operations, ShellTextResources text, CancellationToken cancellationToken)
    {
        var lines = new List<ReportLineViewModel>(operations.Count);
        List<ReportLineViewModel> steps = [];
        List<ReportOperationFlowNodeViewModel> nodes = [];
        List<ReportPostbuildInvocationViewModel> invocations = [];
        int sequence = 100;
        ReportLineViewModel? baseInput = Inputs.FirstOrDefault(input => input.Classification == ReportInputClassifications.Base);
        if (baseInput is not null)
        {
            nodes.Add(new ReportOperationFlowNodeViewModel(
                NextFlowNumber(ref sequence),
                text.Get("ReportFlowLoadBase"),
                baseInput.Title,
                text.Get("ReportFlowReferenceInput"),
                text.Get("ReportFlowInput"),
                hasConnector: true));
        }

        int replacements = Inputs.Count(input => input.Classification != ReportInputClassifications.Base);
        if (replacements > 0)
        {
            nodes.Add(new ReportOperationFlowNodeViewModel(
                NextFlowNumber(ref sequence),
                text.Get("ReportFlowApplyReplacements"),
                FormatReplacementFlowDetail(replacements, text),
                text.Get("ReportFlowInputsHint"),
                text.Get("ReportFlowReplace"),
                hasConnector: true));
        }

        int invocationCount = 0;
        string? postbuildStatus = null;
        foreach (ReportOperationRead operation in operations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string kind = operation.RecordedLabels?.Kind ?? operation.Codes?.Kind.ToString() ?? string.Empty;
            bool isProcessor = operation.IsProcessor;
            string name = isProcessor ? text.Get("ReportPostbuildRefresh")
                : string.IsNullOrWhiteSpace(operation.OperationId) ? kind : operation.OperationId;
            ReportLineViewModel line = CreateOperationLine(operation, kind, name, isProcessor, text);
            string flowStatus = operation.Succeeded ? text.Get("ReportFlowOk") : line.OperationStatus;
            lines.Add(line);
            // A runtime-only command appears in the flow and Postbuild, but has no separate step detail.
            if (!line.HasCodeBlock)
            {
                nodes.Add(new ReportOperationFlowNodeViewModel(
                    NextFlowNumber(ref sequence),
                    isProcessor ? text.Get("ReportFlowPostbuildRefresh") : line.Title,
                    line.OperationTarget,
                    name.Trim(),
                    flowStatus,
                    hasConnector: true));
            }
            if (line.HasCodeBlock || line.HasRuntimeCommands)
            {
                AddPostbuildInvocations(invocations, operation.Sequence, line, text);
                postbuildStatus = flowStatus;
                invocationCount += operation.Commands.Count;
            }
            else
            {
                steps.Add(line);
            }
        }

        if (postbuildStatus is not null)
        {
            nodes.Add(new ReportOperationFlowNodeViewModel(
                NextFlowNumber(ref sequence),
                text.Get("ReportFlowRefreshHeader"),
                FormatPostbuildFlowDetail(invocationCount, text),
                text.Get("ReportFlowPostbuildHint"),
                postbuildStatus,
                hasConnector: true));
        }

        if (!string.IsNullOrWhiteSpace(OutputFileName))
        {
            // Only the English output node abbreviates the localized success label.
            nodes.Add(new ReportOperationFlowNodeViewModel(
                NextFlowNumber(ref sequence),
                text.Get("ReportFlowWriteOutput"),
                OutputFileName,
                text.Get("ReportFlowFinalArtifact"),
                IsClean && text.Language == ShellLanguage.English ? text.Get("ReportFlowOk") : RawStatus));
        }

        return (lines, steps, nodes, invocations);
    }

    private static string NextFlowNumber(ref int sequence)
    {
        string number = sequence.ToString(CultureInfo.InvariantCulture);
        sequence += 100;
        return number;
    }

    private static string FormatReplacementFlowDetail(int count, ShellTextResources text)
    {
        return count == 1
            ? text.Get("ReportFlowOneReplacement")
            : text.FormatInvariant("ReportFlowReplacements", count);
    }

    private static string FormatPostbuildFlowDetail(int count, ShellTextResources text)
    {
        return count == 0
            ? text.Get("ReportFlowPostbuildPlan")
            : count == 1
            ? text.Get("ReportFlowOnePostbuildCommand")
            : text.FormatInvariant("ReportFlowPostbuildCommands", count);
    }
}
