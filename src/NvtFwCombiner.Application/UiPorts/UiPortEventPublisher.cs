// Copyright (c) 2026 MSP/FW3. All rights reserved.

using System.Reflection;

namespace NvtFwCombiner.Application.UiPorts;

/// <summary>Shared post-adoption observer isolation for UI ports and their test drivers.</summary>
public static class UiPortEventPublisher
{
    /// <summary>Calls each captured observer once; one observer failure cannot prevent the others.</summary>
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
                // DynamicInvoke wraps observer failures; ports intentionally isolate them after adoption.
            }
        }
    }
}
