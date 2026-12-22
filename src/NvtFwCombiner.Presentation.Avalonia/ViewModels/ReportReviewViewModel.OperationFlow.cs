using System.Globalization;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static List<ReportOperationFlowNodeViewModel> CreateOperationFlow(
        IReadOnlyList<ReportLineViewModel> inputs,
        IReadOnlyList<ReportLineViewModel> operations,
        string outputFileName,
        string status,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        List<ReportOperationFlowNodeViewModel> nodes = [];
        int sequence = 100;
        ReportLineViewModel[] baseInputs = [.. inputs.Where(input =>
            string.Equals(input.Classification, ReportInputClassifications.Base, StringComparison.Ordinal))];
        if (baseInputs.Length > 0)
        {
            nodes.Add(new ReportOperationFlowNodeViewModel(
                NextFlowNumber(ref sequence),
                text.Get("ReportFlowLoadBase"),
                baseInputs[0].Title,
                text.Get("ReportFlowReferenceInput"),
                text.Get("ReportFlowInput"),
                hasConnector: true));
        }

        ReportLineViewModel[] replacementInputs = [
            .. inputs.Where(input => !string.Equals(
                input.Classification,
                ReportInputClassifications.Base,
                StringComparison.Ordinal)),
        ];
        if (replacementInputs.Length > 0)
        {
            nodes.Add(new ReportOperationFlowNodeViewModel(
                NextFlowNumber(ref sequence),
                text.Get("ReportFlowApplyReplacements"),
                FormatReplacementFlowDetail(replacementInputs.Length, language),
                text.Get("ReportFlowInputsHint"),
                text.Get("ReportFlowReplace"),
                hasConnector: true));
        }

        ReportLineViewModel[] stepOperations = [.. operations.Where(operation => !operation.HasCodeBlock)];
        if (stepOperations.Length > 0)
        {
            foreach (ReportLineViewModel operation in stepOperations)
            {
                nodes.Add(new ReportOperationFlowNodeViewModel(
                    NextFlowNumber(ref sequence),
                    FormatOperationFlowTitle(operation, language),
                    operation.OperationTarget,
                    ExtractOperationFlowName(operation.Title),
                    FormatOperationFlowStatus(operation.OperationStatus, language),
                    hasConnector: true));
            }
        }

        ReportLineViewModel[] commandOperations = [.. operations.Where(operation =>
            operation.HasCodeBlock || operation.HasRuntimeCommands)];
        if (commandOperations.Length > 0)
        {
            int invocationCount = CountRuntimeInvocations(commandOperations);
            nodes.Add(new ReportOperationFlowNodeViewModel(
                NextFlowNumber(ref sequence),
                text.Get("ReportFlowRefreshHeader"),
                FormatPostbuildFlowDetail(invocationCount, language),
                text.Get("ReportFlowPostbuildHint"),
                FormatOperationFlowStatus(commandOperations[^1].OperationStatus, language),
                hasConnector: true));
        }

        if (!string.IsNullOrWhiteSpace(outputFileName))
        {
            nodes.Add(new ReportOperationFlowNodeViewModel(
                NextFlowNumber(ref sequence),
                text.Get("ReportFlowWriteOutput"),
                outputFileName,
                text.Get("ReportFlowFinalArtifact"),
                FormatOperationFlowStatus(status, language)));
        }

        if (nodes.Count == 0 && operations.Count > 0)
        {
            for (int operationIndex = 0; operationIndex < operations.Count; operationIndex++)
            {
                ReportLineViewModel operation = operations[operationIndex];
                nodes.Add(new ReportOperationFlowNodeViewModel(
                    ExtractOperationFlowNumber(operation.Title),
                    FormatOperationFlowTitle(operation, language),
                    operation.OperationTarget,
                    ExtractOperationFlowName(operation.Title),
                    FormatOperationFlowStatus(operation.OperationStatus, language),
                    hasConnector: operationIndex < operations.Count - 1));
            }
        }

        return nodes;
    }

    private static string NextFlowNumber(ref int sequence)
    {
        string number = sequence.ToString(CultureInfo.InvariantCulture);
        sequence += 100;
        return number;
    }

    private static string FormatReplacementFlowDetail(int count, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return count == 1
            ? text.Get("ReportFlowOneReplacement")
            : text.FormatInvariant("ReportFlowReplacements", count);
    }

    private static string FormatPostbuildFlowDetail(int count, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return count == 0
            ? text.Get("ReportFlowPostbuildPlan")
            : count == 1
            ? text.Get("ReportFlowOnePostbuildCommand")
            : text.FormatInvariant("ReportFlowPostbuildCommands", count);
    }

    private static string ExtractOperationFlowNumber(string title)
    {
        int dotIndex = title.IndexOf('.', StringComparison.Ordinal);
        return dotIndex > 0 ? title[..dotIndex] : title;
    }

    private static string ExtractOperationFlowName(string title)
    {
        int dotIndex = title.IndexOf('.', StringComparison.Ordinal);
        return dotIndex > 0 && dotIndex + 1 < title.Length ? title[(dotIndex + 1)..].Trim() : title;
    }

    private static string FormatOperationFlowTitle(
        ReportLineViewModel operation,
        ShellLanguage language)
    {
        return string.Equals(operation.OperationKind, "RunExternalProcessor", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(operation.OperationKind, "run-external-processor", StringComparison.OrdinalIgnoreCase)
            ? ShellTextResources.For(language).Get("ReportFlowPostbuildRefresh")
            : operation.Title;
    }

    private static string FormatOperationFlowStatus(string status, ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        return string.Equals(status, "Succeeded", StringComparison.OrdinalIgnoreCase)
            ? text.Get("ReportFlowOk")
            : string.IsNullOrWhiteSpace(status)
                ? text.Get("UnknownLabel")
                : status;
    }
}
