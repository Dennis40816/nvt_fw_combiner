using System.Globalization;

namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed partial class ReportReviewViewModel
{
    private static void AddPostbuildInvocations(
        List<ReportPostbuildInvocationViewModel> invocations,
        long sequence,
        ReportLineViewModel operation,
        ShellTextResources text)
    {
        if (!operation.HasRuntimeCommands)
        {
            invocations.Add(new ReportPostbuildInvocationViewModel(
                string.Create(CultureInfo.InvariantCulture, $"{sequence}.00"),
                text.Get("ReportProfilePlan"),
                operation.Title,
                operation.OperationStatus,
                operation.CodeBlock,
                text.Get("ReportNoRuntimeInvocation")));
            return;
        }

        for (int index = 0; index < operation.RuntimeCommands.Count; index++)
        {
            ReportRuntimeCommandViewModel command = operation.RuntimeCommands[index];
            invocations.Add(new ReportPostbuildInvocationViewModel(
                string.Create(CultureInfo.InvariantCulture, $"{sequence}.{index + 1:D2}"),
                text.Get("ReportRuntimeInvocation"),
                operation.Title,
                operation.OperationStatus,
                command.ArgumentListEvidence,
                command.WorkingDirectoryDetail));
        }
    }
}
