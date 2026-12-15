namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static List<ReportPostbuildInvocationViewModel> CreatePostbuildInvocations(
        IReadOnlyList<ReportLineViewModel> operations,
        ShellLanguage language)
    {
        var text = ShellTextResources.For(language);
        List<ReportPostbuildInvocationViewModel> invocations = [];
        foreach (ReportLineViewModel operation in operations.Where(operation =>
                     operation.HasRuntimeCommands || operation.HasCodeBlock))
        {
            string operationNumber = ExtractOperationFlowNumber(operation.Title);
            if (operation.RuntimeCommands.Count == 0)
            {
                invocations.Add(new ReportPostbuildInvocationViewModel(
                    $"{operationNumber}.00",
                    text.Get("ReportProfilePlan"),
                    operation.Title,
                    operation.OperationStatus,
                    operation.CodeBlock,
                    text.Get("ReportNoRuntimeInvocation")));
                continue;
            }

            for (int index = 0; index < operation.RuntimeCommands.Count; index++)
            {
                ReportRuntimeCommandViewModel command = operation.RuntimeCommands[index];
                invocations.Add(new ReportPostbuildInvocationViewModel(
                    $"{operationNumber}.{(index + 1).ToString("D2", System.Globalization.CultureInfo.InvariantCulture)}",
                    text.Get("ReportRuntimeInvocation"),
                    operation.Title,
                    operation.OperationStatus,
                    command.ArgumentListEvidence,
                    command.WorkingDirectoryDetail));
            }
        }

        return invocations;
    }
}
