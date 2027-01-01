namespace NvtFwCombiner.Presentation.Avalonia.ViewModels;

internal sealed class PendingOperations
{
    private readonly Lock _gate = new();
    private TaskCompletionSource? _idle;
    private int _count;

    internal Task WhenIdleAsync()
    {
        lock (_gate)
        {
            return _idle?.Task ?? Task.CompletedTask;
        }
    }

    internal IDisposable Begin()
    {
        lock (_gate)
        {
            if (_count++ == 0)
            {
                _idle = new(TaskCreationOptions.RunContinuationsAsynchronously);
            }
        }
        return new Registration(this);
    }

    private void End()
    {
        lock (_gate)
        {
            if (--_count == 0)
            {
                _idle!.SetResult();
            }
        }
    }

    private sealed class Registration(PendingOperations owner) : IDisposable
    {
        private PendingOperations? _owner = owner;

        public void Dispose()
        {
            Interlocked.Exchange(ref _owner, null)?.End();
        }
    }
}
