using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunService
{
    private static OperationRunSummary ToOperationSummary(
        CompositionOperation operation,
        OperationRunStatus status,
        IReadOnlyList<ExternalProcessInvocation> executedCommands)
    {
        return OperationRunSummary.FromDeclaration(operation, status, executedCommands);
    }

    internal static OperationRunSummary ToPlanningOperationSummary(
        CompositionOperation operation)
    {
        ArgumentNullException.ThrowIfNull(operation);
        return ToOperationSummary(operation, OperationRunStatus.Skipped, []);
    }
}
