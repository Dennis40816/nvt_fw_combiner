namespace NvtFwCombiner.UiSmoke.Tests;

internal static class CancellationProbe
{
    /// <summary>
    /// Waits until the token is cancelled and runs <paramref name="onCancelled"/> before the cancellation
    /// reaches the caller. A separate token registration cannot guarantee this: callbacks run in reverse
    /// registration order, so the cancelled delay can resume the probe and dispose the registration first.
    /// </summary>
    internal static async Task WaitForCancellationAsync(Action onCancelled, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            onCancelled();
            throw;
        }
    }
}
