// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Reflection;

namespace NvtFwCombiner.TestSupport;

/// <summary>Shared observer isolation for copyable port fakes; it has no production registration.</summary>
public static class TestEventPublisher
{
    /// <summary>Calls each captured observer once; one synthetic observer failure cannot prevent the others.</summary>
    public static void Publish(Delegate? handlers, object sender, object arguments)
    {
        foreach (Delegate observer in handlers?.GetInvocationList() ?? [])
        {
            try
            {
                _ = observer.DynamicInvoke(sender, arguments);
            }
            catch (TargetInvocationException)
            {
                // DynamicInvoke wraps observer failures; test fakes intentionally isolate them after adoption.
            }
        }
    }
}
