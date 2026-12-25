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
        foreach (ReportOperationRead operation in operations)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool isProcessor = string.Equals(operation.Kind, "RunExternalProcessor", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(operation.Kind, "run-external-processor", StringComparison.OrdinalIgnoreCase);
            string name = isProcessor ? text.Get("ReportPostbuildRefresh")
                : string.IsNullOrWhiteSpace(operation.OperationId) ? operation.Kind : operation.OperationId;
            ReportLineViewModel line = CreateOperationLine(operation, name, isProcessor, text);
            lines.Add(line);
            // A runtime-only command appears in the flow and Postbuild, but has no separate step detail.
            if (!line.HasCodeBlock)
            {
                nodes.Add(new ReportOperationFlowNodeViewModel(
                    NextFlowNumber(ref sequence),
                    isProcessor ? text.Get("ReportFlowPostbuildRefresh") : line.Title,
                    line.OperationTarget,
                    name.Trim(),
                    FormatOperationFlowStatus(line.OperationStatus, text),
                    hasConnector: true));
            }
            if (line.HasCodeBlock || line.HasRuntimeCommands)
            {
                AddPostbuildInvocations(invocations, operation.Sequence, line, text);
                invocationCount += operation.Commands.Count;
            }
            else
            {
                steps.Add(line);
            }
        }

        if (invocations.Count > 0)
        {
            nodes.Add(new ReportOperationFlowNodeViewModel(
                NextFlowNumber(ref sequence),
                text.Get("ReportFlowRefreshHeader"),
                FormatPostbuildFlowDetail(invocationCount, text),
                text.Get("ReportFlowPostbuildHint"),
                FormatOperationFlowStatus(invocations[^1].Status, text),
                hasConnector: true));
        }

        if (!string.IsNullOrWhiteSpace(OutputFileName))
        {
            nodes.Add(new ReportOperationFlowNodeViewModel(
                NextFlowNumber(ref sequence),
                text.Get("ReportFlowWriteOutput"),
                OutputFileName,
                text.Get("ReportFlowFinalArtifact"),
                FormatOperationFlowStatus(RawStatus, text)));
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

    private static string FormatOperationFlowStatus(string status, ShellTextResources text)
    {
        return string.Equals(status, "Succeeded", StringComparison.OrdinalIgnoreCase)
            ? text.Get("ReportFlowOk")
            : string.IsNullOrWhiteSpace(status)
                ? text.Get("UnknownLabel")
                : status;
    }
}
