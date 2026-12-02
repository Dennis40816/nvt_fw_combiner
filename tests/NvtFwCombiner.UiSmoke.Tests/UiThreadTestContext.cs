using System.Collections.Concurrent;

namespace NvtFwCombiner.UiSmoke.Tests;

internal sealed class UiThreadTestContext : SynchronizationContext, IDisposable
{
    private readonly BlockingCollection<(SendOrPostCallback Callback, object? State)> _workItems = [];
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Thread _thread;
    private readonly Lock _gate = new();
    private bool _closed;

    public UiThreadTestContext()
    {
        _thread = new Thread(Run)
        {
            IsBackground = true,
            Name = nameof(UiThreadTestContext),
        };
        _thread.Start();
        _started.Task.GetAwaiter().GetResult();
    }

    public int ThreadId { get; private set; }

    public Task InvokeAsync(Func<Task> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        bool queued = TryQueue(
            async _ =>
            {
                try
                {
                    await action();
                    completion.SetResult();
                }
                catch (Exception exception)
                {
                    completion.SetException(exception);
                }
            },
            null);
        ObjectDisposedException.ThrowIf(!queued, this);
        return completion.Task;
    }

    public override void Post(SendOrPostCallback callback, object? state)
    {
        ArgumentNullException.ThrowIfNull(callback);
        // Work that a finished test left running can resume after Dispose. Like a UI thread that has shut down, this
        // context drops it. A throw here would surface on the thread pool and fail the whole test run.
        _ = TryQueue(callback, state);
    }

    private bool TryQueue(SendOrPostCallback callback, object? state)
    {
        lock (_gate)
        {
            if (_closed)
            {
                return false;
            }

            _workItems.Add((callback, state));
            return true;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _closed = true;
            _workItems.CompleteAdding();
        }

        if (!_thread.Join(TimeSpan.FromSeconds(5)))
        {
            throw new InvalidOperationException("The UI test thread did not stop.");
        }

        _workItems.Dispose();
    }

    private void Run()
    {
        ThreadId = Environment.CurrentManagedThreadId;
        SetSynchronizationContext(this);
        _started.SetResult();
        foreach ((SendOrPostCallback callback, object? state) in _workItems.GetConsumingEnumerable())
        {
            callback(state);
        }
    }
}
