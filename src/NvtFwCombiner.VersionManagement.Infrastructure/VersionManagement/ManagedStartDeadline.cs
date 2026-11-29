namespace NvtFwCombiner.Infrastructure.VersionManagement;

/// <summary>Bounds a managed start, including its synchronous contained-launch preparation.</summary>
internal sealed class ManagedStartDeadline
{
    private static readonly TimeSpan CleanupWaitTimeout =
        2 * ManagedProcessTermination.DefaultWaitTimeout;
    private readonly CancellationTokenSource _deadline;
    private readonly TimeProvider _timeProvider;
    private int _creationStarted;

    internal ManagedStartDeadline(
        TimeSpan readyDeadline,
        CancellationToken cancellationToken,
        CancellationToken testDeadlineSignal = default,
        TimeProvider? timeProvider = null)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, testDeadlineSignal);
        _deadline.CancelAfter(readyDeadline);
    }

    internal CancellationToken Token => _deadline.Token;

    // Called inside the global process-start gate, after the final repository validation.
    internal bool TryBeginCreation()
    {
        if (Token.IsCancellationRequested)
        {
            return false;
        }
        _ = Interlocked.Exchange(ref _creationStarted, 1);
        return !Token.IsCancellationRequested;
    }

    internal async Task<TResult> RunAsync<TResult>(
        Func<Task<TResult>> start,
        Func<TResult> terminationUnconfirmed,
        CancellationToken cancellationToken)
    {
        Task<TResult> worker = Task.Run(start);
        try
        {
            TResult result = await worker.WaitAsync(Token).ConfigureAwait(false);
            if (Volatile.Read(ref _creationStarted) == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
            return result;
        }
        catch (OperationCanceledException) when (Token.IsCancellationRequested)
        {
            // Once native creation began, its worker owns the terminal result.
            // READY may have been accepted just before cancellation; discarding
            // that result would leave a live accepted child without a state commit.
            // Before creation, wait for lease release with the same bound, then
            // preserve caller cancellation even if the worker returns a result.
            bool cancelledBeforeCreation = cancellationToken.IsCancellationRequested &&
                Volatile.Read(ref _creationStarted) == 0;
            try
            {
                TResult result = await worker.WaitAsync(
                        CleanupWaitTimeout,
                        _timeProvider,
                        CancellationToken.None)
                    .ConfigureAwait(false);
                if (!cancelledBeforeCreation)
                {
                    return result;
                }
            }
            catch (OperationCanceledException) when (cancelledBeforeCreation)
            {
                // The worker has completed its pre-creation cleanup.
            }
            catch (TimeoutException)
            {
                if (!cancelledBeforeCreation)
                {
                    return terminationUnconfirmed();
                }
            }
            throw;
        }
        finally
        {
            if (worker.IsCompleted)
            {
                _deadline.Dispose();
            }
            else
            {
                _ = worker.ContinueWith(
                    completed =>
                    {
                        _ = completed.Exception;
                        _deadline.Dispose();
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }
    }
}
