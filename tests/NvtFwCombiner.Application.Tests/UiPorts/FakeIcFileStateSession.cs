// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Reflection;
using NvtFwCombiner.Application.UiPorts;

namespace NvtFwCombiner.Application.Tests.UiPorts;

/// <summary>Copyable C1 fake; one queued reload replaces an immutable publication atomically.</summary>
public sealed class FakeIcFileStateSession : IIcFileStateSession
{
    // Protected by the UI-thread-only fixture lifecycle; no background callbacks are started.
    private IcFileStateSnapshot? _next;

    /// <summary>Creates normal, empty or 500-row state.</summary>
    public FakeIcFileStateSession(UiPortSample sample = UiPortSample.Normal)
    {
        Current = UiPortSamples.State(sample);
    }

    /// <inheritdoc />
    public IcFileStateSnapshot Current { get; private set; }
    /// <inheritdoc />
    public event EventHandler<IcFileStateSnapshot>? Changed;

    /// <summary>Arranges a transaction result without changing Current.</summary>
    public void QueueReload(IcFileStateSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _next = snapshot;
    }

    /// <inheritdoc />
    public ValueTask<IcFileStateSnapshot> ReloadAsync(CancellationToken cancellationToken)
    {
        IcFileStateSnapshot next = cancellationToken.IsCancellationRequested
            ? Current with
            {
                Problems = [new IcFileLoadProblem(new IcFileLocation("ic/demo.yaml", null, null),
                    UiPortSamples.Message("ic.reload.cancelled"))],
            }
            : _next ?? Current;
        _next = cancellationToken.IsCancellationRequested ? _next : null;
        if (!ReferenceEquals(next, Current))
        {
            Current = next;
            foreach (Delegate observer in Changed?.GetInvocationList() ?? [])
            {
                try
                {
                    _ = observer.DynamicInvoke(this, Current);
                }
                catch (TargetInvocationException)
                {
                    // DynamicInvoke wraps observer failures. One observer cannot prevent publication.
                }
            }
        }

        return ValueTask.FromResult(Current);
    }
}
