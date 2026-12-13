namespace NvtFwCombiner.Presentation.Avalonia;

/// <summary>One capture-run boundary for History insertion and all shell local-state queues.</summary>
internal sealed class CapturePersistenceScope(bool capture)
{
    internal bool AllowHistoryInsertion => !capture;
    internal bool AllowLocalStateWrites => !capture;

    internal void QueueLocalState(Action enqueue)
    {
        if (AllowLocalStateWrites)
        {
            enqueue();
        }
    }
}
