using NvtFwCombiner.Application.ExternalTools;
using NvtFwCombiner.Domain.Composition;

namespace NvtFwCombiner.Application.Composition;

public sealed partial class CompositionRunService
{
    private async ValueTask<CompositionExecutionResult> ExecutePlanAsync(
        CompositionRunRequest request,
        BoundInputs boundInputs,
        IDictionary<string, IReadOnlyList<ExternalProcessInvocation>> executedCommandsByOperationId,
        CompositionRunProgressPublisher progressPublisher,
        CancellationToken cancellationToken,
        CompositionPlan? rulePlan = null, DateTimeOffset? startedAtLocal = null)
    {
        CompositionExecutionInput input = new(boundInputs.InputBytes, startedAtLocal);
        return _externalProcessor is null
            ? await CompositionEngine.ExecuteAsync(rulePlan ?? request.CompiledComposition.Plan, input, null, cancellationToken).ConfigureAwait(false)
            : await CompositionEngine.ExecuteAsync(
                rulePlan ?? request.CompiledComposition.Plan,
                input,
                (operation, inputBytes, stagedSources, stagedArtifacts, token) =>
                    TransformExternalProcessorAsync(
                        request,
                        operation,
                        inputBytes,
                        stagedSources,
                        stagedArtifacts,
                        executedCommandsByOperationId,
                        progressPublisher,
                        token),
                cancellationToken).ConfigureAwait(false);
    }

    private async ValueTask<CompositionExternalProcessorResult> TransformExternalProcessorAsync(
        CompositionRunRequest request,
        CompositionOperation operation,
        ReadOnlyMemory<byte> inputBytes,
        IReadOnlyList<ExternalProcessorStagedSource> stagedSources,
        IReadOnlyList<ExternalProcessorStagedArtifact> stagedArtifacts,
        IDictionary<string, IReadOnlyList<ExternalProcessInvocation>> executedCommandsByOperationId,
        CompositionRunProgressPublisher progressPublisher,
        CancellationToken cancellationToken)
    {
        ExternalProcessorInvocation invocation = operation.ExternalProcessorInvocation!;
        ExternalProcessorRequest processorRequest;
        try
        {
            processorRequest = new ExternalProcessorRequest(
                request.CompiledComposition.V2Details.Provenance.Context is IPhysicalCompilationContext { BankReference: not null }
                    ? $"{request.RunId}.operation-{operation.Sequence}"
                    : $"{request.RunId}.{operation.OperationId}",
                invocation.ProcessorId,
                invocation.ToolBindingId,
                inputBytes,
                invocation.AllowedWriteRanges,
                request.IcNumberSelection,
                stagedSources,
                stagedArtifacts,
                ResolveExternalProcessorIcCount(request.CompiledComposition),
                invocation.ProtocolPlan);
        }
        catch (ArgumentException exception)
        {
            return CompositionExternalProcessorResult.Failed([
                new CompositionIssue(
                    "external-processor.request.invalid",
                    exception.Message,
                    operation.OperationId),
            ]);
        }

        progressPublisher.Report(CompositionRunPhase.RunningExternalProcessor);
        ExternalProcessorResult processorResult = await _externalProcessor!
            .TransformAsync(processorRequest, cancellationToken)
            .ConfigureAwait(false);
        if (processorResult.ExecutedCommands.Count > 0)
        {
            executedCommandsByOperationId[operation.OperationId] = processorResult.ExecutedCommands;
        }

        return processorResult.Succeeded
            ? CompositionExternalProcessorResult.Success(processorResult.OutputBytes)
            : CompositionExternalProcessorResult.Failed(processorResult.Issues);
    }

    private static int? ResolveExternalProcessorIcCount(CompiledComposition compiledComposition)
    {
        return compiledComposition.V2Details.Provenance.Context is IPhysicalCompilationContext mapContext
            ? mapContext.TopologySelection?.ChipCount
            : null;
    }
}
