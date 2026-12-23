namespace NvtFwCombiner.Bootstrap.Tests;

internal sealed class CliChoiceRecordingExecution(
    ICompositionExecution inner, Action? beforeExecute = null, CompositionRefusal? refusal = null) : ICompositionExecution
{
    internal List<AcceptedCompositionExecutionRequest> Requests { get; } = [];

    public async ValueTask<CompositionRunOutcome> ExecuteAsync(AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        beforeExecute?.Invoke();
        return refusal ?? await inner.ExecuteAsync(request, progress, cancellationToken);
    }
}
