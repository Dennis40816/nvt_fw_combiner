namespace NvtFwCombiner.Bootstrap.Tests;

internal sealed class CliChoiceRecordingExecution(
    ICompositionExecution inner, Action<AcceptedCompositionExecutionRequest>? beforeExecution = null) : ICompositionExecution
{
    internal List<AcceptedCompositionExecutionRequest> Requests { get; } = [];

    public async ValueTask<CompositionRunResult> ExecuteAsync(AcceptedCompositionExecutionRequest request,
        CompositionRunProgressFeed progress, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        beforeExecution?.Invoke(request);
        return await inner.ExecuteAsync(request, progress, cancellationToken);
    }
}
